# Spec Delta

## ADDED Requirements

### Requirement: Avaliação ponta a ponta pela API local

A avaliação SHALL usar SQLite isolado como fonte persistente e backend para regras,
consultas e escritas. Frontend SHALL apresentar dados e enviar comandos pela API
local, sem carteira real embutida em código, assets ou bundle. Falha da API SHALL
não ativar fonte fixa nem confirmar simulação somente no browser.

#### Scenario: Consultar e modificar contrato importado
- **WHEN** abrir contrato do lote aprovado e confirmar edição ou pagamento válido na avaliação
- **THEN** SHALL consultar e enviar o comando pela API, que valida e persiste a alteração no SQLite isolado
- **AND** frontend SHALL anunciar sucesso somente com confirmação do backend, preservando o protocolo de resultado incerto se a resposta se perder

#### Scenario: API indisponível na avaliação
- **WHEN** falhar uma consulta ou o envio de um comando à API local
- **THEN** SHALL apresentar falha ou resultado incerto conforme o estágio, sem substituir dados por seed ou simulação financeira em memória
- **AND** SHALL não anunciar escrita concluída sem confirmação persistida confiável

#### Scenario: Verificar distribuição da interface
- **WHEN** inspecionar fontes, assets e build frontend da avaliação
- **THEN** SHALL não conter a carteira real, planilha preenchida ou seed derivado de clientes reais
- **AND** dados aprovados SHALL chegar à interface somente pelas respostas da API local, sem confundir essa ausência no bundle com invisibilidade dos dados exibidos no navegador

### Requirement: Sessão privada de avaliação identificada

A execução de avaliação SHALL exigir banco local explícito e identificar na UI que
edições/pagamentos são simulações descartáveis, com aviso de seleção parcial quando
aplicável. SHALL não usar banco padrão implicitamente, publicar dados reais ou
alterar autenticação, loopback e proteção de origem existentes.

#### Scenario: Abrir seleção aprovada em banco isolado
- **WHEN** iniciar explicitamente avaliação com banco preparado e lote de seleção correspondente
- **THEN** SHALL mostrar identidade sanitizada/escopo do lote e aviso persistente de simulação nas telas locais
- **AND** SHALL não enviar caminho do banco, manifesto privado ou segredo ao browser

#### Scenario: Omitir destino da avaliação
- **WHEN** solicitar sessão de avaliação sem caminho explícito ou com lote/metadados incompatíveis
- **THEN** SHALL recusar antes de disponibilizar comandos comerciais de avaliação
- **AND** SHALL não abrir o banco padrão nem esconder falha usando dados demonstrativos

#### Scenario: Preservar modos já existentes
- **WHEN** iniciar demonstração pública ou modo local comum sem avaliação
- **THEN** SHALL manter os contratos existentes sem importar dados reais para a demonstração ou rotular operação comum como simulação

### Requirement: Simulações e referência sem alteração da carteira

A avaliação SHALL usar o dia de abertura como referência fixa da sessão e preservar
datas históricas comprovadas. Simulações SHALL persistir apenas no banco selecionado.
Complementar/recomeçar avaliação SHALL usar outro banco vazio; abrir/recarregar SHALL
não apagar, restaurar ou repetir pagamentos automaticamente.

#### Scenario: Simular e reiniciar
- **WHEN** editar ou pagar contrato durante avaliação e reiniciar no mesmo banco
- **THEN** SHALL conservar a alteração nessa base e renovar a referência na nova abertura
- **AND** SHALL continuar identificando simulação, sem alterar a planilha original ou banco operacional

#### Scenario: Recarregar não descarta simulações
- **WHEN** recarregar a interface ou encerrar/reabrir a stack depois de escrita confirmada
- **THEN** SHALL recuperar pela API os dados persistidos no mesmo SQLite, com IDs e valores conservados e revisão refletindo somente as escritas confirmadas
- **AND** a designação descartável SHALL não autorizar reset, seed ou restauração automática dessa base

#### Scenario: Conferir atrasos sem deslocar o passado
- **WHEN** abrir avaliação em dia posterior à referência de conferência do lote
- **THEN** SHALL calcular situação com os vencimentos originais e o dia de abertura
- **AND** SHALL manter histórico sem data fora dos recebimentos mensais, sem copiar cor histórica como atraso atual

#### Scenario: Renovar seleção sem apagar a anterior
- **WHEN** preparar outro banco com seleção complementada
- **THEN** SHALL iniciar a nova avaliação somente por escolha explícita desse destino
- **AND** SHALL não migrar pagamentos simulados, substituir a base anterior ou alegar que as alterações foram reais
