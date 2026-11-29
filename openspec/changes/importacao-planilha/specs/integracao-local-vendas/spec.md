# Spec Delta

## MODIFIED Requirements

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
