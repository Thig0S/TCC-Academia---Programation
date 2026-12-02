# Spec Delta

## MODIFIED Requirements

### Requirement: Coleções de abertas e quitadas consultáveis

A aplicação SHALL apresentar em Vendas somente Ativas com saldo positivo e em Quitadas somente Ativas com saldo zero. Inativas e Prejuízo SHALL ter coleções/rotas próprias, sem aparecer na listagem normal. As quatro listas SHALL preservar identidade e dados da venda, exibir o mesmo contrato de oito colunas e abrir detalhes pelo nome do cliente. SHALL não haver coluna Ações, links Visualizar/Editar nas linhas ou menu substituto; Editar SHALL permanecer no detalhe conforme elegibilidade atual.

#### Scenario: Consultar as duas coleções
- **WHEN** a pessoa acessar Vendas e Quitadas com o conjunto sintético inicial
- **THEN** SHALL encontrar somente Ativas na coleção correspondente ao saldo, sem duplicá-las
- **AND** SHALL ver exatamente Cliente, CPF, Telefone, Valor Total, Parcelas, Saldo, Próximo vencimento e Situação, nessa ordem
- **AND** quitadas SHALL mostrar Quitada, saldo zero, todas as parcelas pagas e ausência de próximo vencimento, sem data inventada
- **AND** Parcelas SHALL mostrar quantidade paga/quantidade total sem “pagas/total” no cabeçalho; Saldo SHALL manter o saldo devedor e Valor Total SHALL manter o total-base atualmente exibido, sem trocar pelo total efetivo com acréscimos

#### Scenario: Preservar identidade entre nomes semelhantes
- **WHEN** existirem vendas com nomes semelhantes e a pessoa acionar o nome de uma linha
- **THEN** SHALL abrir somente o detalhe da venda identificada naquela linha
- **AND** o nome acessível do link SHALL permitir distinguir cliente e ID sem depender de hover ou tornar a linha inteira clicável

#### Scenario: Prejuízo fora das listas normais
- **WHEN** uma venda com saldo aberto for marcada Prejuízo, inclusive com pagamento anterior
- **THEN** SHALL aparecer na seção Prejuízo e desaparecer das listagens normais, mesmo ao alterar pesquisa e filtros
- **AND** reabri-la SHALL restaurar status Ativo e lista normal, preservando a mesma venda

#### Scenario: Consultar as coleções administrativas com o mesmo conteúdo
- **WHEN** a pessoa acessar Inativas ou Prejuízo com vendas elegíveis
- **THEN** SHALL ver as mesmas oito colunas, na mesma ordem, de Vendas e Quitadas
- **AND** SHALL não ver Data da venda ou Ações como colunas nem Visualizar/Editar nas linhas
- **AND** acionar o nome SHALL abrir o detalhe do mesmo ID, mantendo a situação financeira atual sem substituí-la pelo status administrativo

#### Scenario: Apresentar identificação conhecida e desconhecida
- **WHEN** as quatro coleções contiverem CPF/telefone conhecidos ou ausentes no legado
- **THEN** CPF conhecido SHALL usar o formato XXX.XXX.XXX-XX e telefone conhecido SHALL usar (DD) XXXX-XXXX ou (DD) XXXXX-XXXX, preservando zeros à esquerda
- **AND** cada campo ausente SHALL mostrar “Não informado no legado”, sem valor fictício, sem ocultar o outro campo e sem impedir acesso ao detalhe
- **AND** a identificação visual SHALL não alterar o valor armazenado ou a busca parcial por dígitos

#### Scenario: Preservar consulta após retirar a coluna de data
- **WHEN** a pessoa pesquisar data da venda completa, ordenar pelas opções existentes ou paginar qualquer coleção
- **THEN** SHALL manter resultados, elegibilidade, ordem e paginação atuais sem depender da presença de Data da venda como coluna
- **AND** o detalhe SHALL continuar mostrando a data da venda; filtros, estados vazios e falhas SHALL manter os contratos existentes

### Requirement: Consulta acessível e sem mutações

A consulta SHALL preservar limites do modo, dois temas, teclado, foco e privacidade.
Pesquisar, limpar, paginar e navegar SHALL não alterar negócios. Cadastro, edição e
recebimento SHALL depender de confirmação explícita, sem exportação em Vendas.
Tabelas/busca SHALL ser legíveis nos viewports existentes, com rolagem horizontal
restrita à tabela. O modo local SHALL distinguir carregamento/falha de vazio/ausência.

#### Scenario: Consultar por teclado em ambos os temas
- **WHEN** a pessoa pesquisar, limpar, abrir detalhes e retornar por teclado nos dois temas e viewports técnicos
- **THEN** SHALL alcançar controles com foco perceptível, rótulos inequívocos, cabeçalhos e situações textuais
- **AND** resultados SHALL ser anunciáveis sem mover foco durante digitação e ações SHALL não depender de hover
- **AND** texto comum SHALL alcançar contraste 4,5:1; texto grande, foco e controles essenciais 3:1
- **AND** região de rolagem da tabela SHALL ser identificável e operável por teclado, sem corte do restante da página

#### Scenario: Navegar sem alterar ou persistir vendas
- **WHEN** consultar listas/detalhes, pesquisar, limpar, alternar temas e recarregar
- **THEN** SHALL não criar ou modificar vendas, pagamentos ou dados pessoais por essas ações nem gravar negócios, cookies ou preferências no browser
- **AND** SHALL não consultar serviços externos ou expor mecanismos globais de teste para mutar estado
- **AND** no demo SHALL restaurar referência/conjunto inicial sem persistência; no local SHALL consultar SQLite pela API sem inserir seed, mantendo negócios existentes
- **AND** recortes históricos somente leitura SHALL não impedir comandos atuais, que continuam exigindo confirmação explícita

#### Scenario: Acessar ações funcionais e refletir alterações
- **WHEN** acessar Nova venda em Vendas, Editar no detalhe de venda originada de qualquer uma das quatro coleções, ou Receber no detalhe elegível
- **THEN** SHALL abrir o fluxo da venda correta com nomes acessíveis contextualizados, sem ações fictícias ou edição diretamente nas linhas
- **AND** sucesso confirmado SHALL atualizar ou invalidar consultas da fonte do modo, com ajuste de página inválida após redução da coleção
- **AND** Vendas e Quitadas SHALL continuar sem quatro cartões globais, busca global ou exportação

#### Scenario: Não inventar vazio durante falha local
- **WHEN** consulta local estiver pendente, falhar ou retornar detalhe contratualmente ausente
- **THEN** SHALL apresentar respectivamente carregamento, falha recarregável ou venda não encontrada com retorno
- **AND** SHALL não reutilizar dados de outro ID ou apresentar erro de banco como venda ausente

#### Scenario: Editar pelo detalhe e cancelar com foco
- **WHEN** abrir o nome de uma venda em Vendas, Quitadas, Inativas ou Prejuízo, acionar Editar no detalhe e cancelar antes do envio
- **THEN** SHALL retornar ao detalhe do mesmo ID, preservando registros e valores e restituindo foco ao acionador quando presente, com alternativa lógica quando ausente
- **AND** confirmar edição válida em vez de cancelar SHALL refletir a identificação corrigida nas listas sem mudar dados financeiros
- **AND** acesso direto à URL de edição SHALL permanecer suportado; a retirada do link da linha SHALL não criar bloqueio de autorização novo

### Requirement: Fidelidade visual e âncoras integradas

As consultas e links afetados SHALL seguir as referências de `frontend/public/imgs/exemplos/` em composição, densidade, superfícies, tipografia, espaçamento, bordas, cantos, cores e estados nos dois temas. Âncoras de menu, cliente, edição no detalhe e retorno/breadcrumb SHALL integrar-se ao design, sem azul/sublinhado padrão permanente, preservando semântica, destinos e acessibilidade. O refinamento visual SHALL manter os contratos de conteúdo, paginação, densidade desktop, telas estreitas e zoom definidos nesta especificação.

#### Scenario: Comparar light e dark e percorrer links
- **WHEN** comparar consultas nos dois temas aos HTMLs `mercadao_oculos_dashboard_light.html` e `mercadao_oculos_dashboard_dark.html`, às imagens complementares de listagem/detalhe e `exemploDesignDark.png`, e percorrer links por teclado
- **THEN** SHALL encontrar fundo claro/tabelas brancas no claro, fundo quase preto/superfícies grafite/texto claro no escuro, identidade vermelha nos destaques e selos com texto
- **AND** links SHALL ter hover/foco perceptíveis, sublinhado permitido nesses estados, contraste e indicação ativa corretos; texto na lateral SHALL contrastar com sua superfície, sem redesenhar a lateral existente
- **AND** diferenças funcionais aprovadas SHALL ser preservadas: sem cartões em Vendas, busca global duplicada, controles de janela/notificação ou ações fictícias; dados pessoais das referências SHALL não ser copiados

#### Scenario: Preservar densidade e acesso ao conteúdo após refinamento visual
- **WHEN** consultar listas e detalhes em 1366×768/100%, viewport 390×844 e zoom nativo de 200%, nos dois temas
- **THEN** em 1366×768/100% com dez resultados e textos curtos, listas SHALL mostrar dez linhas, cabeçalhos, critérios e faixa/total, além da navegação de paginação quando necessária, sem rolagem vertical da página
- **AND** as tabelas de Vendas, Quitadas e parcelas SHALL usar tipografia de dados de 18 px e padding de célula consistente: 10 px horizontal e 4 px vertical nos dados, 10 px horizontal e 8 px vertical nos cabeçalhos, com line-height de 20 px
- **AND** no cenário desktop de detalhe com até dez parcelas, entrada e descrição curta, detalhes SHALL mostrar cliente e venda lado a lado e todas essas parcelas sem rolagem vertical da página; parcelas excedentes SHALL permanecer acessíveis em região de rolagem interna identificável
- **AND** se a fonte/padding da tabela exceder o viewport, a composição dos blocos existentes de cliente/venda SHALL ser compactada/reorganizada antes de aceitar rolagem vertical, sem remover campos ou reduzir sua legibilidade
- **AND** em 390×844, zoom nativo de 200% ou textos extensos, a interface SHALL admitir reorganização e rolagem acessível, sem impor a ausência de rolagem do cenário desktop padrão; rolagem horizontal necessária SHALL ficar restrita à região da tabela
- **AND** o refinamento SHALL não ocultar informações, ações permitidas, foco ou controles para reproduzir visualmente as referências, nem adotar as oito linhas dos HTMLs ou reduzir artificialmente fontes

#### Scenario: Refinar painel de listagem sem mudar consulta
- **WHEN** abrir Vendas, Quitadas, Inativas ou Prejuízo e utilizar pesquisa, link do cliente e paginação
- **THEN** critérios, tabela e rodapé SHALL compor um conjunto visual coerente com painéis arredondados, cabeçalho de superfície suave, separadores e realce perceptível de hover/foco
- **AND** Vendas e Quitadas SHALL compartilhar fonte de 18 px, line-height de 20 px e padding de célula consistente, preservando as dez linhas no desktop e contendo eventual rolagem horizontal na região da tabela
- **AND** Nova venda em Vendas SHALL ter destaque de ação principal, preservando seu destino; o nome do cliente SHALL continuar identificável e operável sem depender de hover ou de linha clicável; Editar SHALL estar no detalhe e Visualizar SHALL não existir nas linhas
- **AND** busca local, opções atuais de situação, ausência de filtro extra em Quitadas e estados vazios SHALL permanecer inalterados; as quatro listas SHALL usar as oito colunas definidas nesta especificação; não SHALL existir aviso global persistente, ação conjunta “Limpar critérios” ou atalho contextual para Quitadas no cabeçalho; o acesso pelo menu lateral SHALL permanecer
- **AND** nas abertas, “Limpar pesquisa” SHALL preservar a situação, “Nova venda” SHALL ocupar a posição da ação removida na faixa e limpar o termo junto de selecionar “Todas” SHALL restaurar a lista completa
- **AND** selos SHALL usar fundo suave e texto contrastante de situação nos dois temas, sem trocar classificações por Em dia, Vencida ou Pendente dos HTMLs

#### Scenario: Refinar detalhe sem substituir sua página ou histórico
- **WHEN** visualizar uma venda aberta, quitada, com entrada ou com parcelas excedentes
- **THEN** blocos de cliente/venda, valores e situação SHALL receber hierarquia visual e superfícies coerentes com os HTMLs, adaptadas à composição compacta do MVP
- **AND** a tabela de parcelas SHALL usar a mesma fonte de 18 px e padding de célula de Vendas/Quitadas, preservando até dez parcelas no cenário desktop padrão e contendo rolagem horizontal dentro de sua região
- **AND** detalhe SHALL continuar página com retornos explícitos, edição e recebimento conforme elegibilidade, sem conversão para modal
- **AND** todos os dados existentes SHALL permanecer disponíveis, incluindo descrição quando presente, entrada separada, total pago, saldo, próximo vencimento, quantidade de parcelas e datas/formas de pagamento do histórico
