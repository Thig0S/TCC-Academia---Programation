# Contrato IPC → API local

## Envelope fechado

- Pedido nativo: `{ "operacao": <enum textual>, "dados": <JSON textual> }`.
- Operações permitidas: somente os 12 valores da matriz abaixo; nenhuma URL, método,
  porta, header, caminho de banco, argumento de processo ou nome de comando é aceito
  como dado controlável pelo frontend.
- Resposta de transporte: `{ "status": <HTTP status>, "corpo": <JSON textual ou vazio> }`.
  O corpo é preservado como texto; o bridge não converte centavos, datas, IDs, revisão,
  Problem Details ou contratos de resposta.
- Corpos de escrita são validados por allowlist estrita e encaminhados sem reserializar
  o JSON original. Chaves extras são rejeitadas. Valores monetários permanecem inteiros
  em centavos; `revisaoEsperada` permanece texto decimal canônico até `long.MaxValue`.
- O caminho é sempre relativo ao host interno `http://127.0.0.1:5070`; esse host, o
  Bearer e headers são responsabilidade exclusiva do cliente Rust da tarefa 4.2, nunca
  do envelope. A validação/mapeamento da tarefa 4.1 não faz I/O.
- O cliente nativo usa `no_proxy()`, política de redirect `none`, timeout delimitado e
  retry `never()`. Só encaminha com o processo próprio vivo e a sessão validada antes
  do envio; após a resposta, revalida o processo. Um erro/perda depois do envio é
  indeterminado, especialmente para escrita: não há repetição, replay ou promessa de
  rollback. Status HTTP e corpo textual são devolvidos sem tradução pelo Rust.
- O `HttpBackendDesktop` transforma somente requisições relativas Angular para as
  rotas desta matriz em nomes `operacao` fechados. Query strings são decodificadas e
  validadas contra os parâmetros esperados; corpos de escrita JSON são serializados
  uma vez para o envelope, sem conversão de campos financeiros ou revisão. O Rust
  repete a validação da allowlist antes do HTTP e continua sendo a fronteira final.
- Resposta nativa 2xx vira `HttpResponse`; demais status HTTP viram
  `HttpErrorResponse` com o status e o corpo JSON preservados para o parser existente
  de Problem Details. JSON inválido conserva o status e resulta em erro de parse;
  falha IPC/transporte vira status `0`. `unsubscribe` descarta a resposta localmente,
  mas não cancela um envio já iniciado nem desfaz uma operação confirmada.

## Matriz autorizada

| Operação IPC | HTTP local | Query/corpo permitido | Observação |
| --- | --- | --- | --- |
| `consultar_sessao` | `GET /api/v1/sessao` | `{}` | Sessão do processo próprio |
| `consultar_colecao` | `GET /api/v1/vendas` | `colecao`, `referencia` | Coleção fechada: `Abertas`, `Quitadas`, `Inativas`, `Prejuizo` |
| `consultar_venda` | `GET /api/v1/vendas/detalhe` | `vendaId`, `referencia` | ID é um valor de query codificado, nunca parte arbitrária de rota |
| `consultar_periodo` | `GET /api/v1/periodo` | `inicio`, `fim`, `referencia` | Datas ISO civis |
| `consultar_relatorio_mensal` | `GET /api/v1/relatorios/mensal` | `ano`, `mes`, `referencia` | Ano 1–9999, mês 1–12 |
| `consultar_resumo` | `GET /api/v1/resumo` | `referencia` | — |
| `consultar_visao_geral` | `GET /api/v1/visao-geral` | `referencia` | — |
| `cadastrar_venda` | `POST /api/v1/vendas` | Contrato de cadastro existente | `entrada` opcional; valor em centavos |
| `editar_cliente` | `PUT /api/v1/vendas/cliente` | Contrato de edição existente | `vendaId` dentro do objeto JSON |
| `alterar_status` | `PUT /api/v1/vendas/status` | Contrato de status existente | `Ativo`, `Inativo`, `Prejuizo` |
| `registrar_pagamento` | `POST /api/v1/recebimentos` | Contrato de recebimento existente | `vendaId`, `parcelaId`, centavos, data/forma |
| `corrigir_pagamento` | `PUT /api/v1/recebimentos` | Contrato de correção existente | `vendaId`, `recebimentoId`, centavos, data/forma |

## Recusas locais

Enum desconhecido, JSON inválido, query incompleta/extra, tipo incorreto, data inválida,
ID vazio/com controles, revisão não canônica, dinheiro não inteiro/não negativo, enum
financeiro desconhecido ou campo de corpo não allowlisted falha no mapeador antes de
qualquer HTTP. Não há operação para health, proxy, shell, arquivos, backup/restauração,
URL, host, porta, método, header ou caminho arbitrário. Nenhuma rota recebe query ou
header fornecido diretamente pelo caller.

Fonte contratual: `VendasEndpoints.MapVendasEndpoints` e os modelos da `FonteVendasHttp`
em Angular. Mudanças nessas rotas devem atualizar esta matriz e os testes Rust em conjunto.
