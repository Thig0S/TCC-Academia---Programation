## REMOVED Requirements

### Requirement: Bloco de conteúdo centralizado nas páginas selecionadas

**Reason**: A solicitação do usuário reverte a centralização e pede a restauração do layout anterior nas páginas selecionadas.

**Migration**: Remover wrappers e estilos de largura máxima/margens automáticas introduzidos pela Change `centralizar-conteudo-e-cadastro-venda`; preservar conteúdo, alinhamento interno existente e comportamento responsivo. O acesso lateral “Cadastrar Venda” não é afetado.
