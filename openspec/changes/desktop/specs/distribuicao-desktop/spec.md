# Spec Delta

## Purpose

Distribuir e verificar um piloto desktop privado para Windows x64, independente de
ferramentas de desenvolvimento e com preservação e recuperação dos dados locais.

## ADDED Requirements

### Requirement: Instalação autocontida por usuário

O pacote SHALL instalar o piloto por usuário Windows x64 e oferecer atalho de
abertura. SHALL incluir frontend, backend, runtime .NET e dependências nativas
necessárias, sem exigir Node, SDK .NET, Rust, Angular CLI ou runtime .NET externo
no computador de destino. Plataforma/build efetivamente verificados SHALL ser registrados.

#### Scenario: Computador sem ferramentas de desenvolvimento
- **WHEN** instalar e abrir o pacote em Windows x64 limpo da matriz declarada
- **THEN** SHALL executar interface, regras e persistência locais somente com os componentes distribuídos
- **AND** SHALL registrar versão do Windows e dependências efetivas sem alegar outras plataformas verificadas

### Requirement: Instalação e uso offline

Após obtenção do instalador completo, instalação e uso SHALL funcionar sem conexão
externa, incluindo o runtime WebView2 quando ausente. Assets SHALL estar no pacote;
o aplicativo SHALL não exigir CDN ou serviço remoto. Prompts/permissões do sistema
SHALL ser documentados, sem orientar desativar proteções do Windows.

#### Scenario: WebView2 ausente e rede desligada
- **WHEN** instalar em ambiente limpo sem WebView2 e sem rede
- **THEN** SHALL disponibilizar o componente necessário a partir do pacote e permitir abrir o piloto
- **AND** SHALL registrar prompts ou elevação efetivamente exigidos pelo sistema

#### Scenario: WebView2 já disponível
- **WHEN** instalar e usar offline em ambiente com WebView2 compatível
- **THEN** SHALL abrir sem download adicional e sem dependência de assets externos

### Requirement: Preservação em manutenção do aplicativo

Reinstalação, atualização manual e desinstalação SHALL preservar banco e backups do
piloto. Instalação SHALL não executar migrations, substituir dados por seed nem
restaurar automaticamente. Atualização SHALL exigir aplicativo fechado; schema mais
novo que o suportado SHALL ser recusado na abertura sem downgrade mutável.

#### Scenario: Reinstalar ou atualizar manualmente
- **WHEN** fechar o piloto com dados sintéticos e reinstalar ou instalar candidato compatível
- **THEN** SHALL manter IDs, histórico e revisão, observando backup antes da preparação posterior

#### Scenario: Desinstalar sem apagar dados
- **WHEN** remover o aplicativo com base e backups existentes
- **THEN** SHALL remover binários/atalhos sem excluir a pasta privada de dados e salvaguardas
- **AND** reinstalação SHALL conseguir reabrir os dados compatíveis preservados

#### Scenario: Aplicativo aberto ou schema futuro
- **WHEN** tentar atualizar com aplicativo aberto ou abrir schema futuro com versão antiga
- **THEN** SHALL impedir manutenção conflitante ou abertura mutável conforme o caso, sem matar processo alheio ou apagar base

### Requirement: Recuperação offline sem SDK

A distribuição SHALL incluir ferramenta e instruções para verificar backup e
restaurar offline sem SDK .NET. SHALL manter os requisitos de confirmação de destino,
ausência de conexões, integridade, salvaguarda e reabertura de
`recuperacao-banco-local`. Resultado comercial incerto SHALL exigir conferência,
não restauração ou repetição automática.

#### Scenario: Restaurar base sintética
- **WHEN** fechar o piloto e confirmar restauração de backup compatível com a ferramenta distribuída
- **THEN** SHALL recuperar os mesmos IDs/revisão e preservar salvaguarda do destino anterior
- **AND** SHALL permitir consultar os dados recuperados após abertura do piloto

#### Scenario: Recuperação não pode ser confirmada
- **WHEN** backup estiver corrompido, o destino estiver em uso ou faltar confirmação
- **THEN** SHALL recusar sem destruir destino, backup ou estado anterior recuperável

### Requirement: Release privado identificado e verificável

Cada candidato SHALL ter versão, checksum, instruções e evidências sintéticas
vinculadas ao instalador testado. SHALL declarar ausência de assinatura, possíveis
avisos do Windows e proibição de uso operacional/dados reais. Conclusão técnica SHALL
exigir verificação nativa em máquina limpa; testes browser ou mocks não a substituem.

#### Scenario: Aceitar candidato para avaliação técnica
- **WHEN** concluir a matriz de instalação, fluxos financeiros, reinício, falhas, recuperação e manutenção no executável instalado
- **THEN** SHALL registrar ambiente, checksum, resultados reais e verificações não executadas, sem dados pessoais ou segredos
- **AND** SHALL distinguir êxito técnico de homologação/aceite da ótica

#### Scenario: Máquina limpa indisponível
- **WHEN** só houver testes de desenvolvimento/browser ou não for possível executar a matriz nativa
- **THEN** SHALL manter a verificação pendente sem declarar release validado ou Change integralmente concluída

### Requirement: Distribuição web independente

O piloto SHALL não alterar o build demonstrativo padrão nem exigir API, credencial
ou runtime nativo para GitHub Pages. A stack local de desenvolvimento SHALL manter
proxy e gate de origem existentes. Bibliotecas e configuração desktop SHALL permanecer
isoladas da composição web.

#### Scenario: Abrir demonstração sem backend
- **WHEN** construir e abrir a demonstração web padrão com API desligada
- **THEN** SHALL manter dados sintéticos em memória e descarte das alterações ao recarregar, sem tentar IPC desktop

#### Scenario: Executar modo local de desenvolvimento
- **WHEN** usar a stack local existente após inclusão do piloto
- **THEN** SHALL manter credencial no proxy e as recusas de Host/Origin/Fetch Metadata, sem liberar CORS

### Requirement: Identidade de ícone local do aplicativo

O aplicativo desktop Windows SHALL usar o ícone Tauri derivado do asset de logo
fornecido, e os builds web/local/desktop SHALL referenciar um favicon local derivado
do mesmo asset. A geração SHALL preservar conteúdo e transparência sem cortar o
lettering; assets e APIs Tauri permanecem isolados conforme a composição correspondente.

#### Scenario: Build web e desktop com a identidade fornecida
- **WHEN** construir demonstração web, modo local e aplicativo desktop Tauri
- **THEN** SHALL carregar o favicon local nos três builds e o ícone Windows no pacote Tauri
- **AND** SHALL manter a imagem nas proporções originais dentro do canvas quadrado
- **AND** SHALL manter a demonstração e o modo local sem dependência da API Tauri
