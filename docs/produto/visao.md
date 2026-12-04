# Visão do produto: StockFlow

## O problema
Pequenas e médias empresas (distribuidoras, indústrias, varejo) costumam controlar estoque em planilha. O resultado é sempre o mesmo: falta do item que mais vende, excesso do que quase não gira e compras feitas "no olho". O StockFlow resolve isso calculando **quando** e **quanto** comprar e avisando automaticamente.

## Para quem
| Persona | O que precisa |
|---|---|
| **Operador de estoque** | Registrar entradas, saídas e ajustes; ver o saldo real |
| **Comprador** | Receber sugestões de compra com quantidade certa e aprovar |
| **Gestor** | Ver a curva ABC, os itens em risco de ruptura e o giro do estoque |

## Escopo do MVP
1. Cadastro de produtos com custo, lead time de reposição e parâmetros de nível de serviço.
2. Movimentação de estoque (entrada, saída, ajuste) com saldo sempre consistente.
3. Pedidos de venda que reservam e baixam o estoque.
4. Cálculo automático de estoque de segurança, ponto de pedido e lote econômico.
5. Alerta e sugestão de compra quando o saldo cai abaixo do ponto de pedido.
6. Curva ABC recalculada todas as noites.
7. Multiempresa (cada empresa só vê os próprios dados) e perfis de acesso.
8. Painel web em Angular.

Fora do MVP: nota fiscal, financeiro, múltiplos depósitos, integração com marketplaces.

## Regras de negócio e fórmulas

Notação: `d̄` = demanda média diária, `σd` = desvio padrão da demanda diária, `L` = lead time em dias, `z` = fator do nível de serviço.

### Estoque de segurança (ES)
```
ES = z × σd × √L
```
Nível de serviço → z: 90% = 1,28 · 95% = 1,65 · 97,5% = 1,96 · 99% = 2,33. Padrão do produto: 95%. O resultado é arredondado para cima, em unidades inteiras.

### Ponto de pedido (PP)
```
PP = d̄ × L + ES
```
Usa o ES já arredondado, para a conta fechar com os números da tela, e também é arredondado para cima.

Quando o saldo disponível (saldo físico − reservas) fica **menor ou igual** ao PP, é hora de comprar, e o sistema gera um alerta e uma [sugestão de compra](#sugestão-de-compra).

#### Situação de reposição
| Situação | Na API | Quando |
|---|---|---|
| **Ruptura** | `Stockout` | Saldo disponível menor ou igual a zero |
| **Atenção** | `Attention` | Saldo disponível menor ou igual ao PP: hora de comprar |
| **OK** | `Ok` | Saldo disponível acima do PP |

As regras valem nessa ordem. Um produto zerado é Ruptura mesmo sem demanda calculada: ele pode não ter vendido justamente porque estava em falta. A lista mostra primeiro as rupturas, depois as atenções e por fim os OK, cada grupo em ordem de SKU.

### Lote econômico de compra (EOQ)
```
EOQ = √( (2 × D × S) / H )
```
`D` = demanda anual (`d̄ × 365`, em unidades), `S` = custo de fazer um pedido (R$), `H` = custo de manter uma unidade por ano (R$). Padrão: `H = custo unitário × taxa de manutenção anual` (25%, configurável). O resultado é arredondado para cima e respeita o múltiplo de embalagem do produto. Sem demanda, o EOQ é zero: não há o que comprar.

O custo de pedido (R$ 50,00 por padrão) e a taxa de manutenção valem para todos os produtos e são configuráveis (veja o README).

### Exemplo completo
Produto com custo de R$ 20,00, lead time de 9 dias, nível de serviço de 95% e embalagem de 12 unidades. Vende em média 10 por dia, com desvio padrão de 4:

| Cálculo | Conta | Resultado |
|---|---|---|
| ES | 1,65 × 4 × √9 = 19,8 | **20** |
| PP | 10 × 9 + 20 | **110** |
| EOQ | √(2 × 3.650 × 50 / 5) = 270,19 → 271 → 23 embalagens | **276** |

Ou seja: quando o saldo disponível chegar a 110, o sistema sugere comprar 276.

### Sugestão de compra
- **Quando nasce:** quando o saldo disponível **chega** ao PP, por reserva, saída manual ou ajuste negativo. Também nasce quando uma entrada não basta para passar do PP. Continuar caindo abaixo do PP não gera outra, porque a compra pode estar a caminho ou o comprador pode não querer comprar.
- **Quantidade:** o EOQ daquele momento. A sugestão guarda também o saldo disponível e o PP que a causaram. Sem demanda, o EOQ é zero e não há sugestão.
- **Uma aberta por produto.** Enquanto o comprador não decide, o mesmo produto não gera outra.
- **Excluir o produto** leva as sugestões dele, mas não é permitido se alguma foi aprovada, porque a mercadoria pode estar a caminho.
- **Decisão:** aberta → aprovada ou rejeitada, com quem decidiu e quando. É final: repetir a mesma decisão não faz nada, e trocá-la não é permitido.
- **Aprovar não mexe no estoque.** A mercadoria entra depois, por uma entrada normal. Pedido ao fornecedor está fora do MVP.
- **Conferência da noite:** todo dia, às 2h de Brasília, o sistema confere todos os produtos e cria as sugestões que nenhuma movimentação acusou. São os produtos que estão no PP ou abaixo dele porque o PP subiu (a demanda cresceu ou o cadastro mudou) ou porque nunca tiveram saldo.
- **Mesma falta:** na conferência da noite, uma decisão vale até a próxima entrada de mercadoria ou ajuste positivo do produto. Um produto aprovado ou rejeitado não é sugerido de novo toda noite, porque a compra pode estar a caminho ou o comprador pode não querer comprar.
- **O que não gera sugestão:** um produto com EOQ zero, mesmo em ruptura. Sem demanda, o sistema não sabe quanto comprar, e alguém precisa decidir pela situação de reposição.
- **Produto já reabastecido:** se a mercadoria chega antes de o Worker avaliar a queda, não há sugestão.
- **Quando pode repetir com a compra a caminho:** numa entrega parcial que não passa do PP, na noite seguinte a um ajuste positivo que não passa do PP, ou quando um cancelamento leva o saldo acima do PP e uma venda nova o cruza outra vez. O comprador pode rejeitar.

### Curva ABC
1. Valor de consumo de cada produto nos últimos 12 meses = quantidade vendida × custo unitário.
2. Ordenar do maior para o menor e calcular o percentual acumulado. Em caso de empate, vale a ordem do SKU.
3. A classe sai do percentual acumulado **antes** do produto: abaixo de 80% é **A**, abaixo de 95% é **B**, e o resto é **C**.
4. Produto sem venda no período = **C**.

O produto que cruza a linha fica na classe de cima. Sem isso, um produto que sozinho é 100% das vendas seria C. Exemplo com quatro produtos que pesam 50%, 30%, 15% e 5%: o acumulado antes de cada um é 0%, 50%, 80% e 95%, então as classes são A, A, B e C. Com poucos produtos, pode não haver nenhum B ou C.

- **Custo:** é o custo unitário atual do produto, não o da época da venda. Mudar o custo recalcula os 12 meses.
- **Período:** 12 meses incluindo hoje. O dia é o de Brasília (UTC−3) e vira à meia-noite de lá: uma venda às 23h conta na data de quem vendeu. Na demanda, que usa dias UTC, o dia de hoje fica fora porque distorce a média; aqui é uma soma, e o dia incompleto não atrapalha.
- **Classe gravada:** o relatório usa as vendas de agora, e não a classe gravada. A resposta pode vir do cache, que é descartado a cada expedição e a cada mudança de produto. A conferência da noite grava a classe de cada produto, e a situação de reposição mostra essa classe com a data do cálculo. Ela pode estar um dia atrasada, e fica vazia até a primeira noite do produto.

### Valor em estoque
Valor = soma de saldo físico × custo unitário de todos os produtos.

- **Reservado conta:** a unidade reservada está no depósito e só sai na expedição.
- **Custo:** é o custo unitário atual do produto, como na curva ABC. O sistema não guarda quanto foi pago em cada compra.
- **Agora:** o valor é calculado na hora, junto com a quantidade de produtos em ruptura e em atenção. Essas contagens usam o mesmo cálculo da situação de reposição.

### Regras de estoque
- O saldo físico nunca fica negativo. Uma saída maior que o saldo é rejeitada.
- A reserva nunca passa do saldo físico: `0 ≤ reservado ≤ físico`.
- Saída manual e ajuste negativo só levam o saldo **disponível**. O reservado pertence aos pedidos: para baixá-lo, cancele o pedido antes.
- Uma reserva só acontece se houver saldo disponível. Pedido sem saldo fica como "aguardando estoque".
- Toda movimentação registra data, usuário, motivo e documento de origem (auditoria).
- Ajustes de inventário exigem motivo.
- O mesmo evento processado duas vezes não pode baixar o estoque duas vezes (idempotência).

### Pedido de venda
```mermaid
stateDiagram-v2
    [*] --> Criado
    Criado --> Reservado: saldo para todos os itens
    Criado --> AguardandoEstoque: falta saldo em algum item
    AguardandoEstoque --> Reservado: nova tentativa com saldo
    Reservado --> Expedido: baixa físico e reserva
    Criado --> Cancelado
    AguardandoEstoque --> Cancelado
    Reservado --> Cancelado: devolve a reserva
```
- **Reserva tudo ou nada.** Se todos os itens têm saldo disponível, todos são reservados e o pedido fica Reservado. Se falta em qualquer item, nada é reservado e o pedido fica Aguardando estoque. Assim o estoque não fica preso num pedido que não pode ser expedido.
- **A reserva é automática, feita pelo Worker.** O pedido nasce Criado, e a reserva vem logo depois. Quando o saldo disponível aumenta (entrada, ajuste positivo ou cancelamento de um pedido reservado), os pedidos que esperam por aquele produto tentam de novo, sem ação manual.
- **Ordem da espera:** do pedido mais antigo para o mais novo, pulando quem não cabe no saldo. Um pedido grande pode esperar mais, mas o estoque não fica parado.
- Também dá para tentar a reserva na hora, pelo endpoint `reserve`.
- **Expedir** só vale para pedido Reservado. Baixa o físico e a reserva juntos e gera uma saída do tipo **venda** (`Sale`) por item, com o número do pedido (`SO-000123`) como documento de origem. Só essas saídas entram na demanda e na curva ABC.
- **Cancelar** devolve a reserva. Um pedido expedido não pode ser cancelado.
- Expedir um pedido já expedido e cancelar um já cancelado não fazem nada (idempotência). Uma venda nunca baixa o estoque duas vezes.
- A reserva não gera movimentação: a movimentação registra o saldo físico. O pedido guarda quem o criou e quem mudou o status por último, e quando.
- Saídas de venda só nascem da expedição. O registro manual de movimentação não aceita o tipo `Sale`.

### Demanda usada nos cálculos
- `d̄` e `σd` vêm das saídas por venda dos últimos 90 dias completos, até ontem. O dia de hoje fica fora porque ainda não terminou e puxaria a média para baixo. Aqui os dias são UTC e viram às 21h de Brasília, diferente da curva ABC.
- Os dias de histórico contam a partir da **primeira venda** do produto, até 90. Com 45 dias de histórico, a média divide por 45.
- Dia sem venda conta como demanda zero.
- `σd` é o desvio padrão amostral (n − 1), porque o período é uma amostra usada para prever a demanda futura.
- Produto com menos de 30 dias de histórico usa a demanda informada manualmente no cadastro. Ela não tem desvio, então ES = 0 e PP = d̄ × L.
- Produto com 30 dias ou mais de histórico que não vendeu nada na janela tem demanda zero, mesmo com demanda manual no cadastro: o histórico vale mais. Isso inclui o produto que não vendeu porque estava em ruptura.
- Com menos de 30 dias de histórico e sem demanda manual, não há dados para calcular: ES, PP e EOQ ficam em zero e a origem da demanda é `None`.

### Perfis de acesso
Toda ação exige login, e cada pessoa tem um perfil:

| Ação | Operador | Comprador | Gestor |
|---|---|---|---|
| Consultar produtos, saldo, histórico e pedidos | ✅ | ✅ | ✅ |
| Registrar movimentações | ✅ | ❌ | ✅ |
| Criar, reservar, expedir e cancelar pedidos | ✅ | ❌ | ✅ |
| Criar, editar e excluir produtos | ❌ | ✅ | ✅ |
| Ver a reposição; ver, aprovar e rejeitar sugestões de compra | ❌ | ✅ | ✅ |
| Ver o painel do gestor: valor em estoque, itens em risco e curva ABC | ❌ | ❌ | ✅ |

- O nome do usuário assina as movimentações, os pedidos e as decisões de compra. O que o sistema faz sozinho é assinado por `system`, um nome que ninguém pode ter.
- Os registros feitos antes de existir login continuam assinados por `anonymous`.

### Empresas
- Cada produto, saldo, movimentação, pedido e sugestão de compra pertence a uma empresa. Cada pessoa também, e só a uma.
- Ninguém vê nem altera os dados de outra empresa, qualquer que seja o perfil. Para quem é de fora, um registro de outra empresa não existe.
- O **SKU** é único por empresa. O **nome de usuário** é único no sistema todo, porque o login não pergunta a empresa.
- Os **pedidos** são numerados por empresa, a partir do `SO-000001`. A numeração pode ter falhas, mas nunca se repete dentro da empresa.
- O custo de pedido e a taxa de manutenção ainda valem para todas as empresas.
- A conferência da noite é uma por empresa, e a falha de uma não para as outras. O painel que controla essas execuções é da operação do sistema, e não de um perfil, porque mostra todas as empresas.
- Não há cadastro de empresas: a primeira nasce com o primeiro gestor.

## Glossário
| Termo | Significado |
|---|---|
| Saldo físico | Quantidade que existe no estoque |
| Reserva | Quantidade comprometida com pedidos ainda não expedidos |
| Saldo disponível | Saldo físico − reservas |
| Ruptura | Produto sem saldo disponível, mesmo sem demanda calculada |
| Lead time | Dias entre fazer o pedido ao fornecedor e o produto chegar |
| Giro | Quantas vezes o estoque se renova em um período |
