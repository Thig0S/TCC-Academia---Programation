# publicacao-github-pages Specification

## Purpose

Definir a publicação estática da aplicação demonstrativa no GitHub Pages pela branch permanente `deploy/github-pages`, sem integração à `main`.

## ADDED Requirements

### Requirement: Publicação exclusiva pela branch de demonstração

O workflow da branch de demonstração SHALL iniciar build e deploy por `push` somente em `deploy/github-pages`. Seus jobs SHALL recusar outras referências, inclusive em execução manual. O ambiente remoto SHALL permitir publicação somente por essa branch; não é necessário modificar o workflow histórico da `main` para impedir que ele dispare.

#### Scenario: Commit publicado na branch de demonstração

- **WHEN** um commit é enviado à branch `deploy/github-pages`
- **THEN** o workflow instala dependências de forma reproduzível, compila a aplicação de produção e publica o artefato no GitHub Pages

#### Scenario: Commit em outra branch

- **WHEN** uma execução usa referência diferente de `deploy/github-pages`, incluindo `main` ou pull request
- **THEN** ela não publica no ambiente `github-pages`

### Requirement: Demonstração sintética independente

A aplicação publicada SHALL usar a composição demonstrativa com seed sintético e estado em memória, sem chamadas comerciais ao backend, credenciais próprias, banco ou artefatos desktop. A branch SHALL permanecer sem PR/merge para `main`.

#### Scenario: Interação e recarga

- **WHEN** uma pessoa interage com dados na demonstração e recarrega a página
- **THEN** o seed é restaurado sem persistência operacional nem chamadas à API comercial

#### Scenario: Continuidade desktop

- **WHEN** a publicação demonstrativa é concluída
- **THEN** suas alterações exclusivas permanecem na branch de deploy e não são integradas automaticamente à versão desktop ou à `main`

### Requirement: Linhas de entrega separadas para demonstração e desktop

O projeto SHALL manter `deploy/github-pages` como linha da demonstração web sintética e `main` como linha de integração da versão final desktop para validação. A evolução desktop SHALL ocorrer em feature branches próprias, com PRD, TDD, SDD, verificações e PR para `main`; o merge exige autorização explícita. A branch demonstrativa SHALL NOT ser mesclada na `main`.

#### Scenario: Retomada da versão final desktop

- **WHEN** o desenvolvimento desktop é retomado após a publicação da demonstração
- **THEN** seu trabalho ocorre em feature branch própria para posterior PR à `main`, sem desenvolvimento direto nela nem merge da branch do Pages
- **AND** a definição dessas linhas não é apresentada como evidência de integração ou validação desktop já realizadas

### Requirement: Artefato estático acessível sob URL de projeto

A publicação SHALL servir a aplicação e seus recursos usando o subcaminho do repositório no GitHub Pages.

#### Scenario: Carregamento da página publicada

- **WHEN** uma pessoa abre a URL de projeto publicada
- **THEN** a aplicação carrega sem falha de caminho em seus recursos estáticos

#### Scenario: Acesso direto a rota da SPA

- **WHEN** uma pessoa abre diretamente uma rota válida da aplicação publicada
- **THEN** o fallback configurado entrega a aplicação para que o roteador Angular resolva a rota

### Requirement: Permissões e publicação restritas

O workflow SHALL usar o mecanismo oficial do GitHub Pages, permissões mínimas necessárias e concorrência que evite publicações obsoletas simultâneas.

#### Scenario: Configuração de hospedagem

- **WHEN** o workflow estiver pronto para publicar
- **THEN** o repositório usa GitHub Actions como fonte do GitHub Pages e o artefato compilado como conteúdo publicado
