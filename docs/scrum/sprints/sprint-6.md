# Sprint 6: Cloud e entrega

**Sprint Goal:** sistema publicado no Azure só em planos gratuitos, com deploy automático e uma experiência pensada para o avaliador: clonar, subir com um comando e entender em poucos minutos, ou abrir a demo sem instalar nada.

> **Mudança de plano em 15/12 ([ADR 0016](../../adr/0016-demonstracao-publica-no-render-e-na-monsterasp.md)):** o Azure recusou a conta gratuita, e o pagamento por uso quebra a regra do projeto. A demonstração foi para o Render e a MonsterASP, sem cartão em nenhum serviço. O texto abaixo é o planning original, com o Azure.

**Datas:** 04/12/2026 a 11/12/2026
**Milestone:** [Sprint 6](https://github.com/frankiwillian/stockflow/milestone/7)
**Quadro:** [StockFlow – Scrum](https://github.com/users/frankiwillian/projects/1)

## Histórias comprometidas

| Ordem | Issue | História | Pontos |
|---|---|---|---|
| 1 | [#73](https://github.com/frankiwillian/stockflow/issues/73) | Painel mostra a data de amanhã na curva ABC depois das 21h | 2 |
| 2 | [#78](https://github.com/frankiwillian/stockflow/issues/78) | [S6-03] Dados de demonstração | 2 |
| 3 | [#75](https://github.com/frankiwillian/stockflow/issues/75) | [S6-01] Imagens Docker de produção | 5 |
| 4 | [#76](https://github.com/frankiwillian/stockflow/issues/76) | [S6-02] Deploy no Azure com CD | 8 |
| 5 | [#77](https://github.com/frankiwillian/stockflow/issues/77) | [S6-04] README final e vitrine do projeto | 3 |

**Total comprometido:** 20 story points. As Sprints 1 a 5 entregaram 20, 18, 19, 18 e 20, então o compromisso está no limite da velocidade. Se a sprint apertar, a #73 é a primeira candidata a sair, porque nenhuma outra depende dela.

**Dependências:** a S6-01 sobe com os dados da S6-03. A S6-02 publica as imagens da S6-01 e os dados da S6-03. A S6-04 descreve as três e vem por último.

**Depende do Franklin, e pode travar a S6-02 e a S6-04:**
- Criar as contas do Azure, da CloudAMQP e da Upstash, e guardar os segredos. Elas precisam existir antes da S6-02.
- Escolher alguém de fora do projeto para a validação da S6-04.

## Decisões do planning
- **A S6-01 subiu de 3 para 5 pontos.** Além dos três Dockerfiles, ela precisa funcionar sem `.env`, com senhas resolvidas sem segredo no repositório, e separar os health checks.
- **A S6-02 subiu de 5 para 8 pontos.** O Worker e o banco não cabem ligados o mês inteiro nas cotas gratuitas, e o sistema precisa dormir sem uso. Isso virou critério de aceite, junto com a garantia de que nada gera cobrança.
- **A S6-03 vem antes da S6-01**, e não na ordem do backlog.
- **A #73 entrou na sprint.** Ela veio da review da Sprint 5.

## Checagem das regras

**100% gratuito:** possível, com limites que definem a S6-02. Cotas conferidas em 04/12/2026, nas páginas e na documentação oficiais.

| Peça | Cota gratuita por mês | O que ela permite |
|---|---|---|
| [Azure Container Apps](https://learn.microsoft.com/azure/container-apps/billing) | 180.000 vCPU-s, 360.000 GiB-s e 2 milhões de requisições | Com 0,5 vCPU e 1 GiB somando Api e Worker, cerca de 100 horas ligado. Um mês tem 720 |
| [Azure SQL Database](https://learn.microsoft.com/azure/azure-sql/database/free-offer) | 100.000 vCore-s por banco, 32 GB. Pausa após 15 minutos sem conexão | Com 0,5 vCore, cerca de 55 horas acordado |
| [CloudAMQP, Little Lemur](https://www.cloudamqp.com/plans.html) | 1 milhão de mensagens, 20 conexões, 100 filas | Sobra. Uma fila parada some em 28 dias |
| [Upstash, Free](https://upstash.com/docs/redis/overall/pricing) | 500 mil comandos, 1 banco, cerca de 250 MB | Sobra. Cadastrar um cartão passa a conta para o plano pago |
| [Azure Static Web Apps, Free](https://learn.microsoft.com/azure/static-web-apps/quotas) | 100 GB de banda, 250 MB por ambiente | Sobra |
| [GitHub Container Registry](https://docs.github.com/en/billing/concepts/product-billing/github-packages) | Grátis para imagens públicas | Substitui o Azure Container Registry, que é pago |

As horas são estimativas nossas, com o menor tamanho que esperamos usar. O consumo real é medido na S6-02.

- **SQL Server Developer** (a imagem do compose) vale para a demonstração local e é proibido em produção. O Azure usa o Azure SQL Database.
- **Docker Desktop** continua grátis para uso pessoal, estudo e [empresas pequenas](https://docs.docker.com/subscription/desktop-license/). O README já indica o Podman e o Rancher Desktop.
- **Registrar no ADR 0003:** a imagem do servidor web do painel (S6-01), o GitHub Container Registry (S6-02) e o que gravar o GIF (S6-04).

**Feito para o avaliador:** a sprint existe para isso.
- **Ajuda:** some o atrito acumulado desde a Sprint 0 (`.env`, connection strings, .NET, Node.js e três terminais), as telas deixam de começar vazias, e a demonstração não pede instalação.
- **Atrito:** com o sistema dormindo, o primeiro acesso à demonstração demora. A tela precisa avisar.
- **Cuidado:** os usuários de teste têm senha pública e hoje só existem em Development. A demonstração precisa deles sem abrir essa porta em outros ambientes.

## Review

## Retrospectiva
