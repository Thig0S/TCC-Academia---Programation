# Proposal

## Why

A carteira da loja permanece em quatro abas de uma planilha heterogênea, enquanto o
modelo atual exige dados que parte do histórico não comprova. Precisamos preparar uma
carga local conciliável antes da distribuição desktop, sem fabricar informações ou
trocar Angular/.NET/SQLite.

## What Changes

- Definir XLSX padronizado v1 e gerar modelo vazio para preparação/conferência humana
  das quatro abas; preservar original privado e origem por aba/linha.
- Oferecer CLI .NET offline para validar, mostrar prévia, confirmar carga inicial
  integral em banco vazio e consultar o lote, sem tela de upload ou endpoint importador.
- Identificar lote semanticamente, persistir proveniência e impedir duplicação;
  confirmar conjunto e registro do lote numa única transação.
- Preservar valores/vencimentos históricos, entrada PC 1 e mapeamento de abas:
  Controle → Ativo; prejuízos → Prejuízo; Encerrados → Ativo quitado, nunca Inativo.
- **BREAKING:** estender modelo/schema/contrato local para contatos desconhecidos em
  vendas importadas e data/forma desconhecidas em recebimentos importados de valor
  comprovado. Atualizar API e cliente local juntos, sem reduzir validação de novos cadastros.
- Distinguir histórico importado imutável; apresentar recebimentos sem data em seção
  e total não mensais, fora de mês/período/série diária, mas incluídos no pago/saldo.
- Incluir backup consistente e restauração offline verificados, migrations com
  preservação de bancos existentes e regressão sintética de ponta a ponta.

Fora: interpretar automaticamente o original por texto/cores, preparar cópia real
preenchida, executar carga real, importar incrementos/mesclar bases, corrigir histórico
importado, reconstruir registros deletados, Tauri, cloud e login humano. Carga real
e aceite operacional exigem autorização posterior própria.

## Capabilities

### New Capabilities

- `importacao-vendas`: modelo padronizado, validação, conferência, lote inicial atômico,
  proveniência e reconhecimento seguro de reexecução.
- `recuperacao-banco-local`: backup consistente e restauração explícita offline de SQLite.

### Modified Capabilities

- `dominio-vendas`: exceções explícitas de legado para identificação, calendário e
  recebimentos incompletos, sem enfraquecer comandos nativos.
- `casos-de-uso-vendas`: projeções/DTOs com histórico sem data e preservação da proveniência.
- `api-local-vendas`: representação de legado e nulabilidade autorizada no contrato local.
- `integracao-local-vendas`: transporte dos novos modelos e avisos fiéis à base local.
- `consulta-vendas`: consulta/busca de dados desconhecidos e histórico somente leitura.
- `formularios-vendas`: edição cadastral legada que preserva/completa ausências sem
  permitir apagar identificação conhecida ou contornar cadastro novo.
- `relatorios-financeiros`: seção não mensal de recebimentos sem data e contatos ausentes.

## Impact

PRD/FON-049/050, RF-044–050, RN-027–031, CA-079–087 e TDD/DEC-045/IMP-01–06.
Afeta domínio C#, Aplicacao, Infraestrutura SQLite/migrations e novo console Importador;
DTOs/mappers API e Angular, formulários, detalhe, busca e Relatórios. Dependência
proposta: Open XML SDK 3.5.1/MIT na Infraestrutura. Fontes privadas continuam fora do Git.
Nenhum código implementado ou dados importados por esta proposal. A revisão dos
artefatos precede novo pedido explícito de apply; sem archive ou PR antecipados.
