# 0012. Cache de consultas com Redis

- **Status:** Aceito
- **Data:** 2026-12-03
- **Autor:** Franklin Ribeiro (com apoio do Claude Code)

## Contexto
A lista de produtos é a consulta mais repetida do sistema, e a curva ABC é a mais pesada, porque soma 12 meses de vendas. As duas mudam pouco entre uma consulta e outra, e mesmo assim cada chamada vai ao banco.

Guardar respostas traz três riscos: mostrar um dado antigo depois de uma alteração, mostrar o dado de uma empresa para outra e parar o sistema quando o cache cai. A decisão precisa tratar os três.

## Opções consideradas
1. **`StackExchange.Redis` direto, num passo do mediator**
   - Prós: nenhum pacote novo. A chave, a invalidação e o comportamento sem o Redis ficam visíveis no código e cobertos por testes. Todas as instâncias da Api veem a mesma invalidação.
   - Contras: umas 300 linhas próprias para manter. Toda resposta do cache é uma ida ao Redis.
2. **`HybridCache` da Microsoft**
   - Prós: pronto, com invalidação por etiqueta e proteção contra muitas consultas iguais ao mesmo tempo.
   - Contras: guarda uma cópia na memória de cada instância, e uma instância não fica sabendo da alteração feita em outra. A cópia pode ser desligada, mas a etiqueta tem o mesmo problema.
3. **Output caching do ASP.NET Core**
   - Prós: guarda a resposta HTTP inteira.
   - Contras: por padrão, não guarda resposta de requisição com login. Seria preciso trocar essa regra de segurança e pôr a empresa na chave à mão.

## Decisão
Usar o **`StackExchange.Redis` num passo do mediator**, o `CachingBehavior`.

- **O que entra:** `GET /api/products`, em cada busca e página, e `GET /api/reports/abc`. O saldo, a situação de reposição e as sugestões ficam fora, porque um número antigo faria o operador ou o comprador decidir errado.
- **Quem diz o quê:** a consulta declara o grupo e a chave dela (`ICachedQuery`), e o comando declara os grupos que ele muda (`IInvalidatesCache`). Cadastrar, alterar e excluir um produto descartam a lista e a curva. Expedir um pedido descarta só a curva.
- **Invalidação por versão:** cada grupo de cada empresa tem uma versão aleatória no Redis, que faz parte da chave das respostas. Invalidar é apagar a versão. As respostas antigas ficam fora de alcance na hora, sem procurar chave por chave, e vencem sozinhas.
- **Leitura ao mesmo tempo que uma alteração:** a versão é lida antes do banco. Uma consulta que começou antes da alteração guarda o resultado na versão antiga, que ninguém mais lê.
- **Por empresa:** a chave começa com a empresa do token ([ADR 0010](0010-multiempresa-por-coluna.md)). Sem empresa, a operação falha. O perfil é conferido antes do cache, então quem não pode ver a curva ABC continua recebendo 403.
- **Comando que falhou:** a recusa por regra de negócio e o "não encontrado" não invalidam nada. Qualquer outra falha invalida, porque o banco pode ter salvado antes dela.
- **Invalidação que falhou:** a instância lembra e a repete antes de usar aquele grupo de novo. Quem alterou um produto com o Redis fora não vê o nome antigo quando ele volta.
- **Validade de 10 minutos:** é o tempo máximo de um dado antigo, se nem essa repetição acontecer. A curva ABC também tem o dia na chave, porque a janela de 12 meses anda à meia-noite de Brasília.
- **Sem o Redis, o sistema continua:** a consulta espera no máximo 500 ms por comando e vai ao banco. Depois de uma falha, as consultas da instância não tentam o Redis por 5 s. As alterações tentam sempre, para não deixar resposta antiga, e por isso podem esperar esses 500 ms enquanto o Redis não responde. A `ConnectionStrings:Redis` é opcional, e o `/health/ready` responde 200 com `Degraded`, para que a plataforma não reinicie nem tire do ar uma Api que funciona.
- **Versão nova do sistema:** a chave tem a identificação da compilação, então uma versão nova não lê o formato da antiga.
- **`X-Cache: HIT` ou `MISS`** no header diz de onde veio a resposta.

## Consequências
- Fica mais fácil: pôr outra consulta no cache, só declarando o grupo e a chave.
- Fica mais difícil: criar um comando que muda o produto ou a venda. É preciso decidir o que ele invalida. Um teste lista todos os comandos e falha quando um novo não está em nenhuma das duas listas, a dos que invalidam e a dos que não.
- **Uma resposta antiga ainda é possível em dois casos, além da queda do Redis descrita abaixo.** O primeiro dura até 10 minutos: a invalidação falhou e a instância caiu antes de repetir, ou outra instância leu o cache antes disso. O segundo dura milissegundos, entre salvar a alteração e invalidar. O log avisa quando a invalidação falha.
- **O Redis grava em disco a cada segundo.** Uma queda abrupta pode perder a última invalidação e trazer a resposta antiga de volta, também por até 10 minutos.
- **Mudar o banco por fora da Api não invalida nada.** A resposta antiga dura até 10 minutos.
- **Muitas consultas iguais ao mesmo tempo, sem nada guardado, vão todas ao banco.** Para o tamanho do projeto, é aceitável.
- **Cada busca diferente ocupa memória no Redis** por até 10 minutos.
- **Cota do Upstash gratuito (500 mil comandos por mês, [ADR 0003](0003-dependencias-licencas-projeto-gratuito.md)):** um `HIT` gasta 2 comandos, um `MISS` gasta de 3 a 5, e uma invalidação gasta 1. O cliente também envia comandos próprios a cada minuto, e cada `/health/ready` faz um `PING` (o resultado vale por 5 s). Na história de deploy, é preciso conferir quanto isso consome. Se a cota acabar, os comandos falham, e o sistema segue pelo banco.
- Revisitar se: a ida ao Redis pesar no tempo de resposta, ou se várias consultas iguais ao mesmo tempo sobrecarregarem o banco.
