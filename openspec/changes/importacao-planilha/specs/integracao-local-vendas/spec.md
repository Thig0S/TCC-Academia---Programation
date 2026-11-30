# Spec Delta

## MODIFIED Requirements

### Requirement: Proveniência obrigatória antes de encaminhar

O proxy SHALL admitir operações apenas com Host único `127.0.0.1:<porta-da-interface>`
e `Sec-Fetch-Site: same-origin`. `VendasLocal__PortaInterface` SHALL aceitar somente
inteiro de 1024 a 65535 e usar 4200 como padrão. Origin presente SHALL corresponder
exatamente a `http://127.0.0.1:<porta-da-interface>`, obrigatório nos comandos.
Selecionar outra porta SHALL não admitir hosts/origens externos, wildcard nem alterar
o destino/endereço da API. Headers duplicados/contraditórios, origem null/externa ou
Fetch Metadata ausente SHALL ser recusados antes de encaminhar ou injetar credencial.
Apenas GET, POST e PUT comerciais SHALL ser encaminhados.

#### Scenario: Negar origem web indevida
- **WHEN** houver Host indevido/duplicado, Origin externo/null/duplicado ou Sec-Fetch-Site ausente, cross-site, same-site ou none
- **THEN** SHALL recusar com resposta genérica sem encaminhamento nem alteração de revisão
- **AND** SHALL não aceitar autorização fornecida pelo chamador como bypass da proteção

#### Scenario: Exigir origem em comandos e negar canais alternativos
- **WHEN** comando não tiver Origin válido, ou houver OPTIONS/upgrade/tentativa de alvo arbitrário
- **THEN** SHALL não encaminhar a operação à API nem fornecer credencial ou CORS permissivo
- **AND** recusa SHALL não depender de executar o corpo comercial

#### Scenario: Configurar porta alternativa sem relaxar loopback
- **WHEN** o listener local e o gate forem configurados com uma porta de interface válida diferente de 4200
- **THEN** Host e Origin SHALL ser validados exatamente para `127.0.0.1` e a porta configurada
- **AND** origens externas e valores inválidos SHALL continuar recusados, e o alvo da API SHALL permanecer independente

### Requirement: Modo local explícito e isolado

A aplicação SHALL oferecer modo local persistido por configuração separada do
demonstrativo padrão. Falha da API SHALL não ativar demonstração, apagar SQLite ou
inserir seed. Modo local SHALL identificar base local, referência e necessidade de
autorização/homologação próprias para dados reais, sem afirmar que toda base é
sintética ou operacionalmente aprovada. SHALL não exigir login humano; demo/testes
SHALL permanecer sintéticos e independentes da base importada.

#### Scenario: Abrir banco vazio sem inventar registros
- **WHEN** abrir modo local com banco preparado vazio
- **THEN** SHALL consultar a API e apresentar vazio somente após sucesso
- **AND** SHALL não copiar dados do modo demonstrativo ou criar registros por consulta

#### Scenario: Preservar dados e renovar referência
- **WHEN** cadastrar no modo local, recarregar o browser e reiniciar API no mesmo banco
- **THEN** SHALL recuperar IDs, histórico e revisão persistidos, sem seed ou reset
- **AND** a recarga SHALL renovar o dia civil da referência, mantendo-o fixo até nova abertura

#### Scenario: Identificar base legada sem declarar homologação
- **WHEN** abrir o modo local com lote previamente importado
- **THEN** SHALL identificar persistência local e limites sem dizer que os dados são necessariamente fictícios ou aprovados
- **AND** demo separado SHALL continuar sem consultar API ou conter dados do lote

## ADDED Requirements

### Requirement: Transporte estrito de desconhecidos legados

Cliente local SHALL preservar proveniência e nulls autorizados em CPF/telefone e
data/forma importadas, sem reconstruir finanças no browser. SHALL aceitar a origem
histórica importada e seção/total sem data documentados, rejeitando enum, tipo ou
nulabilidade incompatíveis. Dados nativos SHALL continuar completos.

#### Scenario: Mapear entrada e histórico incompletos
- **WHEN** receber entrada importada sem forma e histórico importado sem data com valores exatos
- **THEN** SHALL manter os valores/proveniências/ausências nos modelos de leitura e não confundir parcelas pagas com pendentes

#### Scenario: Desconhecido indevido na resposta nativa
- **WHEN** resposta nativa violar as regras de identificação/data/forma ou enum conhecido
- **THEN** SHALL recusar o contrato e apresentar falha, nunca completar por dedução ou ativar seed

#### Scenario: Novo comando com resposta perdida
- **WHEN** pagamento novo de parcela legada for enviado e perder resposta
- **THEN** SHALL manter o protocolo de confirmação incerta, rascunho e conferência explícita sem reenvio automático
