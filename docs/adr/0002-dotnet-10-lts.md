# 0002. .NET 10 (LTS) como plataforma

- **Status:** Proposto
- **Data:** 2026-12-01
- **Autor:** Franklin Ribeiro (com apoio do Claude Code)

## Contexto
O projeto começa em dezembro de 2026 e precisa de uma versão do .NET que receba correções de segurança durante toda a vida do portfólio, que seja a que o mercado está adotando e que funcione nos planos gratuitos do Azure (veja o [ADR 0003](0003-dependencias-licencas-projeto-gratuito.md)).

Situação das versões segundo a [política de suporte da Microsoft](https://dotnet.microsoft.com/platform/support/policy/dotnet-core), conferida em 2026-12-01:

| Versão | Tipo | Fim do suporte |
|---|---|---|
| .NET 8 | LTS | 10/11/2026 (já encerrado) |
| .NET 9 | STS (24 meses) | 10/11/2026 (já encerrado) |
| .NET 10 | LTS | 14/11/2028 |
| .NET 11 | STS (24 meses), lançado em 10/11/2026 | 14/11/2028 |

## Opções consideradas
1. **.NET 8 (LTS)**
   - Prós: é a versão que mais aparece em sistemas legados e tem o maior volume de material na internet.
   - Contras: está **sem suporte desde novembro de 2026**, sem correções de segurança. Começar um projeto novo nela seria um sinal ruim num portfólio.
2. **.NET 11 (STS)**
   - Prós: é a versão mais nova, com os recursos mais recentes. Com a regra de 24 meses para STS, o suporte vai até a mesma data do .NET 10.
   - Contras: saiu há três semanas e o ecossistema ainda está se adaptando: pacotes de terceiros, imagens e ferramentas podem demorar a ter suporte. Por ser STS, cobra atualizar todos os patches para manter o suporte. O mercado e as vagas ainda pedem a LTS. (O .NET 9 também é STS, mas saiu de suporte em 10/11/2026.)
3. **.NET 10 (LTS)**
   - Prós: tem suporte até novembro de 2028 e é a LTS atual, com C# 14, melhorias no ASP.NET Core (OpenAPI nativo, validação em minimal APIs) e no EF Core 10. Tem imagens Docker oficiais e roda no Azure Container Apps.
   - Contras: algumas bibliotecas de terceiros podem demorar a publicar versões com suporte explícito, e há menos material de referência do que para o .NET 8.

## Decisão
Usar **.NET 10 (LTS)** em todos os projetos (`net10.0`), com `Nullable` habilitado e warnings tratados como erro. O `global.json` define a versão mínima do SDK (10.0.203) com `rollForward: latestFeature`. Assim o build local e o CI ficam na linha 10.0 e aceitam patches e feature bands mais novos, mas nunca outra versão major. Além disso, as versões dos pacotes ficam centralizadas no `Directory.Packages.props`.

## Consequências
- Fica mais fácil: ter suporte de segurança garantido até 2028 e usar os recursos mais novos da plataforma, que são justamente os que as vagas atuais pedem.
- Fica mais difícil: quem for avaliar o projeto precisa do SDK do .NET 10 instalado (o README indica o link). Algum pacote pode exigir versão prévia ou alternativa.
- Revisitar se: o .NET 12 (próxima LTS, prevista para novembro de 2027) sair e o projeto continuar ativo. A migração deve acontecer antes de novembro de 2028.
