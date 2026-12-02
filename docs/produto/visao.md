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
Nível de serviço → z: 90% = 1,28 · 95% = 1,65 · 97,5% = 1,96 · 99% = 2,33. Padrão do produto: 95%.

### Ponto de pedido (PP)
```
PP = d̄ × L + ES
```
Quando o saldo disponível (saldo físico − reservas) fica **menor ou igual** ao PP, o sistema gera um alerta e uma sugestão de compra.

### Lote econômico de compra (EOQ)
```
EOQ = √( (2 × D × S) / H )
```
`D` = demanda anual (unidades), `S` = custo de fazer um pedido (R$), `H` = custo de manter uma unidade por ano (R$). Padrão: `H = custo unitário × taxa de manutenção anual` (25%, configurável). O resultado é arredondado para cima e respeita o múltiplo de embalagem do produto.

### Curva ABC
1. Valor de consumo de cada produto nos últimos 12 meses = quantidade vendida × custo unitário.
2. Ordenar do maior para o menor e calcular o percentual acumulado.
3. **A** até 80% do valor acumulado · **B** de 80% a 95% · **C** acima de 95%.
4. Produto sem venda no período = **C**.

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
- Um pedido Aguardando estoque pode tentar reservar de novo depois de uma entrada. A reserva automática na chegada do estoque fica para a mensageria (S3).
- **Expedir** só vale para pedido Reservado. Baixa o físico e a reserva juntos e gera uma saída do tipo **venda** (`Sale`) por item, com o número do pedido (`SO-000123`) como documento de origem. Só essas saídas entram na demanda e na curva ABC.
- **Cancelar** devolve a reserva. Um pedido expedido não pode ser cancelado.
- Expedir um pedido já expedido e cancelar um já cancelado não fazem nada (idempotência). Uma venda nunca baixa o estoque duas vezes.
- A reserva não gera movimentação: a movimentação registra o saldo físico. O pedido guarda quem o criou e quem mudou o status por último, e quando.
- Saídas de venda só nascem da expedição. O registro manual de movimentação não aceita o tipo `Sale`.

### Demanda usada nos cálculos
- `d̄` e `σd` vêm das saídas por venda dos últimos 90 dias.
- Produto com menos de 30 dias de histórico usa a demanda informada manualmente no cadastro.

## Glossário
| Termo | Significado |
|---|---|
| Saldo físico | Quantidade que existe no estoque |
| Reserva | Quantidade comprometida com pedidos ainda não expedidos |
| Saldo disponível | Saldo físico − reservas |
| Ruptura | Falta do produto quando há demanda |
| Lead time | Dias entre fazer o pedido ao fornecedor e o produto chegar |
| Giro | Quantas vezes o estoque se renova em um período |
