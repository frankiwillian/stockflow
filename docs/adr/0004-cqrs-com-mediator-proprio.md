# 0004. CQRS com mediator próprio na camada Application

- **Status:** Proposto
- **Data:** 2026-12-01
- **Autor:** Franklin Ribeiro (com apoio do Claude Code)

## Contexto
No Sprint 1, a camada Application tinha dois serviços (`ProductService` e `StockService`) com vários casos de uso cada, e a validação rodava num filtro de endpoint da Api. A partir do Sprint 2 entram pedidos, cálculos de reposição e relatórios, e cada caso de uso precisa do mesmo tratamento: validação, logging e, mais adiante, cache e outbox.

A S2-01 separa commands (mudam o estado) de queries (só leem), com um pipeline único para os comportamentos transversais. As restrições:

- **Licença:** pela regra do [ADR 0003](0003-dependencias-licencas-projeto-gratuito.md), nada com gratuidade condicionada. O MediatR 13+ tem licença Community limitada a quem fatura menos de US$ 5 milhões por ano, por isso já foi descartado.
- **Portfólio:** CQRS e pipeline de comportamentos aparecem em quase toda vaga .NET. O projeto quer mostrar que entende o padrão, não só que sabe configurar uma biblioteca.
- **Tamanho:** um dev com o Claude Code como par. A solução precisa ser pequena e fácil de ler.

## Opções consideradas
1. **Mediator próprio**: interfaces de request e handler, um `ISender` e behaviors registrados como open generics no DI.
   - Prós: nenhuma dependência nova e nenhum risco de a licença mudar. O código cabe em cerca de 150 linhas, fica todo à vista e é coberto por testes do próprio projeto. Mostra o padrão por dentro.
   - Contras: o código é do projeto e a manutenção também. O despacho usa reflexão uma vez por tipo de request (com cache), então é mais lento que código gerado, o que não pesa no volume de uma API de estoque.
2. **`Mediator` (martinothamar), com source generator**: MIT, versão estável 3.0.2, sem edição paga anunciada ("free and open source, forever" no README).
   - Prós: API parecida com a do MediatR, despacho em código gerado em tempo de compilação, sem reflexão e muito rápido.
   - Contras: o despacho fica em código gerado, menos visível para quem lê o projeto. É mais uma dependência de terceiro, e o caso MediatR mostrou que a licença de uma biblioteca de mediator pode mudar.
3. **MediatR 12, fixado na última versão Apache 2.0**
   - Prós: é a API mais conhecida do mercado.
   - Contras: sem correções a partir do 13. O ADR 0003 já descartou fixar versões antigas que não recebem manutenção.
4. **Wolverine** (MIT)
   - Prós: mediator, mensageria e outbox no mesmo pacote.
   - Contras: é um framework inteiro. Conflita com a decisão de fazer a mensageria com `RabbitMQ.Client` e outbox próprio (Sprint 3) e esconde justamente o que o projeto quer mostrar.
5. **Sem mediator**: os endpoints injetam os handlers direto, com decorators para os comportamentos transversais.
   - Prós: tipagem direta, sem despacho dinâmico.
   - Contras: sem o Scrutor, cada decorator precisa ser registrado à mão para cada handler. Não há um ponto de entrada único para o pipeline.

## Decisão
Adotar a **opção 1, mediator próprio**, em `StockFlow.Application/Common/Messaging`:

- `IRequest<TResponse>` é a base. Os commands implementam `ICommand<TResponse>` (ou `ICommand`, que retorna `Unit`) e as queries implementam `IQuery<TResponse>`. Os handlers implementam `ICommandHandler` ou `IQueryHandler`.
- `ISender.SendAsync` resolve o handler e os `IPipelineBehavior<TRequest, TResponse>` registrados, nesta ordem: **logging → validação → handler**.
- O `LoggingBehavior` registra o nome do request e o tempo gasto, nunca o conteúdo, que pode ter dados pessoais.
- O `ValidationBehavior` roda os validators do FluentValidation e lança `RequestValidationException`, que a Api traduz para `ValidationProblemDetails` 400.
- O commit continua explícito no handler (`IUnitOfWork.SaveChangesAsync`). Um behavior transacional pode ser revisto com o outbox da S3-02.
- Os handlers são `internal sealed` e registrados por varredura do assembly, então o único caminho até eles é o `ISender`.
- Testes de arquitetura garantem que todo request tem exatamente um handler e que query handlers não dependem de `IUnitOfWork`.

A opção 2 é a alternativa natural se o desempenho do despacho virar problema: a API é parecida, e a troca fica restrita à camada Application.

## Consequências
- Fica mais fácil: adicionar um caso de uso (um arquivo com o record, o validator e o handler); adicionar um comportamento transversal (um behavior novo, sem tocar nos handlers); testar handlers isolados.
- Fica mais difícil: o projeto mantém o próprio mediator, e quem vem do MediatR precisa olhar a pasta `Messaging` para entender o despacho (os nomes seguem os do MediatR para facilitar).
- Revisitar se: o despacho por reflexão aparecer num profiling como gargalo; o pipeline precisar de recursos que custem manter (notificações, streaming); ou o `Mediator` (opção 2) mudar de licença, o que tira a alternativa da mesa.
