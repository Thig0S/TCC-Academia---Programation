# Spec Delta

## MODIFIED Requirements

### Requirement: Tema escuro inicial e escolha de sessão

A aplicação SHALL iniciar no tema claro, independentemente da preferência de cores do sistema. A escolha entre claro e escuro SHALL permanecer apenas em memória durante a navegação; recarregar ou abrir uma nova sessão SHALL restaurar o tema claro, sem consultar nem gravar preferência persistente.

#### Scenario: Abrir com preferência de sistema clara ou escura
- **WHEN** a pessoa abrir a aplicação com preferência de sistema clara ou escura
- **THEN** o tema ativo SHALL ser claro em ambos os casos
- **AND** a aplicação SHALL não recuperar preferência de armazenamento do navegador

#### Scenario: Manter a escolha entre rotas e descartá-la ao recarregar
- **WHEN** a pessoa escolher escuro, navegar entre módulos e Quitadas e depois recarregar
- **THEN** o tema escuro SHALL permanecer durante a navegação interna, inclusive em página não encontrada
- **AND** após recarga o tema SHALL voltar ao claro
- **AND** a escolha SHALL não criar cookies, localStorage, sessionStorage ou registros em banco do navegador

### Requirement: Controle de tema acessível

A aplicação SHALL disponibilizar em Configurações controle visível por teclado para alternar entre claro e escuro, com nome acessível, indicação textual e programática do tema ativo e foco perceptível nos dois temas. A alternância SHALL preservar o destino atual e o foco do controle, sem exigir recarga.

#### Scenario: Alternar pelos dois temas usando teclado
- **WHEN** a pessoa focalizar o controle em Configurações e alternar de claro para escuro e novamente para claro
- **THEN** a aparência e a indicação do tema ativo SHALL acompanhar cada mudança
- **AND** o foco SHALL continuar no controle, com o mesmo destino e sem aviso de ambiente

## ADDED Requirements

### Requirement: Remover identificadores e avisos de ambiente da interface

Textos visíveis SHALL não identificar a aplicação como protótipo, demonstração, demo, avaliação ou simulação, nem apresentar avisos sobre dados artificiais, descarte, recarga ou uso local. Mensagens funcionais de erro, validação e confirmação financeira incerta SHALL permanecer.

#### Scenario: Percorrer a interface sem avisos ambientais
- **WHEN** a pessoa percorrer as rotas principais, Configurações e páginas não encontradas
- **THEN** SHALL não encontrar identificadores de protótipo, demonstração, demo, avaliação ou simulação nem avisos de dados artificiais, descarte, recarga ou uso local
- **AND** mensagens funcionais de erro, validação e confirmação financeira incerta SHALL continuar disponíveis

#### Scenario: Conferir superfícies e textos nos dois temas
- **WHEN** a pessoa percorrer todos os destinos nos dois temas
- **THEN** a interface SHALL manter superfícies, identidade e linguagem visual consistentes e legíveis
- **AND** SHALL não apresentar rótulos de protótipo/demonstração/avaliação/simulação ou avisos ambientais
- **AND** foco e contraste SHALL satisfazer os mínimos definidos sem alegação de certificação integral de acessibilidade

#### Scenario: Usar preferência de movimento reduzido
- **WHEN** a preferência de movimento reduzido estiver ativa e a pessoa navegar ou alternar o tema
- **THEN** a compreensão e o acionamento SHALL não depender de animações

#### Scenario: Navegar sem contorno em títulos não interativos
- **WHEN** a pessoa trocar de página por uma aba ou link e o foco programático for movido ao título do conteúdo
- **THEN** o título e a área principal SHALL permanecer sem contorno decorativo nos dois temas
- **AND** links, botões, campos e demais controles SHALL manter indicador perceptível ao receber foco de teclado
