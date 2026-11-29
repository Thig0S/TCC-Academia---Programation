# Spec Delta

## MODIFIED Requirements

### Requirement: Detalhes e parcelas somente da venda selecionada

O detalhe SHALL mostrar identificação, descrição quando preenchida, data da venda,
total, entrada, parcelas, pago, saldo e situação da venda selecionada. SHALL exibir
todas as parcelas com número/total, valor, vencimento, situação e dados de pagamento.
Desconhecidos legados SHALL ser textuais, distintos de pendência. Entrada SHALL ser
parcela 1 Paga nas contagens; resumo SHALL não criar cobrança ou soma adicional.

#### Scenario: Conferir entrada e histórico
- **WHEN** abrir uma venda com entrada e parcelas pagas e pendentes
- **THEN** SHALL mostrar a entrada identificada na parcela 1 Paga, com data/forma efetivas quando comprovadas, contando-a entre as pagas e no total
- **AND** as demais liquidadas SHALL mostrar data/forma efetivas ou desconhecidos legados explícitos; pendentes SHALL indicar ausência desses dados sem inventar valores
- **AND** pago, saldo, quantidade, próximo vencimento e situação SHALL corresponder às mesmas projeções das listas, sem duplicar entrada

#### Scenario: Consultar sem entrada ou descrição
- **WHEN** abrir venda sem entrada e sem descrição
- **THEN** SHALL informar Sem entrada, sem valor/data/forma fictícios de recebimento
- **AND** descrição ausente SHALL não aparecer como texto inventado nem impedir consulta

#### Scenario: Contagem inicial e após lote
- **WHEN** cadastrar R$ 2.000,00 em 10x, entrada de R$ 200,00 já paga, e depois receber as parcelas 2 e 3
- **THEN** listas e detalhe SHALL mostrar inicialmente 1/10 e depois 3/10 pagas, com pago R$ 600,00 e saldo R$ 1.400,00 após o lote
- **AND** a entrada SHALL não oferecer nova ação de recebimento

#### Scenario: Parcela paga com data desconhecida
- **WHEN** abrir detalhe com parcela liquidada por recebimento importado sem data/forma
- **THEN** SHALL mostrar Paga e texto de desconhecido legado, sem usar aparência/mensagem de parcela pendente
- **AND** SHALL identificar origem importada e não oferecer correção Individual desse recebimento

## ADDED Requirements

### Requirement: Identificação desconhecida sem busca enganosa

Listas, detalhes e consultas de cobrança SHALL apresentar identificação ausente como
“Não informado no legado”, sem marcadores fictícios de CPF/telefone. Busca SHALL
ignorar campos ausentes sem exceção ou correspondência universal, preservando nome,
data, coleção, ordenação e paginação atuais.

#### Scenario: Buscar CPF em venda sem CPF
- **WHEN** pesquisar sequência de dígitos que não corresponda a campo conhecido da venda legada
- **THEN** SHALL não incluir a venda apenas porque o CPF/telefone está ausente e não lançar exceção
- **AND** busca por nome/data conhecidos SHALL continuar localizando a venda correta

#### Scenario: Navegar e consultar desconhecidos com acessibilidade
- **WHEN** percorrer listas/detalhe legados nos dois temas e viewports atuais por teclado
- **THEN** SHALL manter rótulos, foco, estados e leitura textual dos desconhecidos sem ocultar ações ou reduzir a legibilidade
