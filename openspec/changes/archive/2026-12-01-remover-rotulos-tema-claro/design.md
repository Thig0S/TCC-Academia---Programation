# Design

## Context

Ver `proposal.md` e PRD FON-052/RF-057–059. O shell Angular concentra o cabeçalho, avisos e barra de navegação; o serviço de tema mantém estado global em signal; Configurações hoje explica modos e sessão. Os modos e seus serviços de dados permanecem fora do escopo. As specs delta detalham o contrato observável.

## Goals / Non-Goals

**Goals:** acomodar a navegação sem cabeçalho global; tornar Configurações a localização do controle acessível; iniciar claro; remover apenas conteúdo ambiental e exportação demonstrativa.

**Non-Goals:** modificar comportamento dos modos, persistência, chamadas API, autorização, dados, cálculos, erros funcionais ou preferência persistente de tema.

## Decisions

1. **Manter um único estado global de tema em memória.** Reutilizar o serviço existente, alterar valor inicial para `light` e expor em Configurações um controle semanticamente nomeado com indicação atual. Alternativa descartada: preferência no armazenamento ou no sistema operacional, que ampliaria comportamento além do solicitado.
2. **Remover avisos na camada de apresentação, não os modos.** Remover renderização e imports/componentes de apresentação que se tornem sem uso, preservando provedores, contexto de sessão e mecanismos de API/persistência. Manter alertas funcionais de confirmação incerta e estados de erro.
3. **Preservar a estrutura de navegação e títulos.** Retirar o bloco de cabeçalho global do shell, mantendo o link de salto, navegação e `router-outlet`; cabeçalhos de página continuam com H1, sem a assinatura ambiental.
4. **Remover a exportação ilustrativa integralmente.** Retirar acionador, explicação e feedback associado, sem adicionar uma exportação funcional nem afetar as consultas financeiras.

## Risks / Trade-offs

- [A remoção ampla de copy pode apagar acidentalmente mensagem funcional] → pesquisar textos e revisar por contexto; manter erros/validações/confirmação incerta.
- [Sem cabeçalho global, usuários podem perder contexto visual] → manter navegação, estado ativo e H1 de cada destino.
- [Mudança no posicionamento do controle pode afetar responsividade/foco] → testar teclado e viewports técnicos em claro e escuro.

## Migration Plan

Não há migração de dados nem configuração. A mudança é entregue atomicamente na interface. Rollback consiste em reverter os componentes de apresentação e o valor inicial do tema, sem impacto nos dados persistidos.

## Open Questions

Nenhuma.
