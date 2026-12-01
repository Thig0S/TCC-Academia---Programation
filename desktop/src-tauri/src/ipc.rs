use serde_json::Value;
use std::str::FromStr;

#[derive(Clone, Copy, Debug, Eq, PartialEq)]
pub enum OperacaoIpc {
    ConsultarSessao,
    ConsultarColecao,
    ConsultarVenda,
    ConsultarPeriodo,
    ConsultarRelatorioMensal,
    ConsultarResumo,
    ConsultarVisaoGeral,
    CadastrarVenda,
    EditarCliente,
    AlterarStatus,
    RegistrarPagamento,
    CorrigirPagamento,
}

impl FromStr for OperacaoIpc {
    type Err = ErroIpc;

    fn from_str(valor: &str) -> Result<Self, Self::Err> {
        match valor {
            "consultar_sessao" => Ok(Self::ConsultarSessao),
            "consultar_colecao" => Ok(Self::ConsultarColecao),
            "consultar_venda" => Ok(Self::ConsultarVenda),
            "consultar_periodo" => Ok(Self::ConsultarPeriodo),
            "consultar_relatorio_mensal" => Ok(Self::ConsultarRelatorioMensal),
            "consultar_resumo" => Ok(Self::ConsultarResumo),
            "consultar_visao_geral" => Ok(Self::ConsultarVisaoGeral),
            "cadastrar_venda" => Ok(Self::CadastrarVenda),
            "editar_cliente" => Ok(Self::EditarCliente),
            "alterar_status" => Ok(Self::AlterarStatus),
            "registrar_pagamento" => Ok(Self::RegistrarPagamento),
            "corrigir_pagamento" => Ok(Self::CorrigirPagamento),
            _ => Err(ErroIpc),
        }
    }
}

#[derive(Clone, Copy, Debug, Eq, PartialEq)]
pub enum MetodoHttp {
    Get,
    Post,
    Put,
}

#[derive(Clone, Debug, Eq, PartialEq)]
pub struct RequisicaoIpc {
    pub metodo: MetodoHttp,
    pub caminho: String,
    pub corpo: Option<String>,
}

#[derive(Clone, Debug, Eq, PartialEq)]
pub struct PedidoIpc {
    pub operacao: String,
    /// JSON text; the bridge validates its shape and passes write bodies through unchanged.
    pub dados: String,
}

#[derive(Clone, Debug, Eq, PartialEq)]
pub struct RespostaIpc {
    pub status: u16,
    /// Response body remains textual JSON (or empty text); the bridge does not map finance data.
    pub corpo: String,
}

#[derive(Clone, Copy, Debug, Eq, PartialEq)]
pub struct ErroIpc;

pub fn mapear_pedido(pedido: &PedidoIpc) -> Result<RequisicaoIpc, ErroIpc> {
    let operacao = OperacaoIpc::from_str(&pedido.operacao)?;
    let dados = serde_json::from_str::<Value>(&pedido.dados).map_err(|_| ErroIpc)?;
    let objeto = dados.as_object().ok_or(ErroIpc)?;

    let (metodo, caminho, corpo) = match operacao {
        OperacaoIpc::ConsultarSessao => {
            validar_chaves(objeto, &[])?;
            (MetodoHttp::Get, "/api/v1/sessao".to_owned(), None)
        }
        OperacaoIpc::ConsultarColecao => {
            validar_chaves(objeto, &["colecao", "referencia"])?;
            let colecao = texto(objeto, "colecao")?;
            if !["Abertas", "Quitadas", "Inativas", "Prejuizo"].contains(&colecao) {
                return Err(ErroIpc);
            }
            let referencia = data(objeto, "referencia")?;
            (
                MetodoHttp::Get,
                format!(
                    "/api/v1/vendas?colecao={}&referencia={}",
                    codificar(colecao),
                    codificar(referencia)
                ),
                None,
            )
        }
        OperacaoIpc::ConsultarVenda => {
            validar_chaves(objeto, &["vendaId", "referencia"])?;
            let venda_id = identificador(objeto, "vendaId")?;
            let referencia = data(objeto, "referencia")?;
            (
                MetodoHttp::Get,
                format!(
                    "/api/v1/vendas/detalhe?vendaId={}&referencia={}",
                    codificar(venda_id),
                    codificar(referencia)
                ),
                None,
            )
        }
        OperacaoIpc::ConsultarPeriodo => {
            validar_chaves(objeto, &["inicio", "fim", "referencia"])?;
            let inicio = data(objeto, "inicio")?;
            let fim = data(objeto, "fim")?;
            let referencia = data(objeto, "referencia")?;
            (
                MetodoHttp::Get,
                format!(
                    "/api/v1/periodo?inicio={}&fim={}&referencia={}",
                    codificar(inicio),
                    codificar(fim),
                    codificar(referencia)
                ),
                None,
            )
        }
        OperacaoIpc::ConsultarRelatorioMensal => {
            validar_chaves(objeto, &["ano", "mes", "referencia"])?;
            let ano = inteiro(objeto, "ano", 1, 9999)?;
            let mes = inteiro(objeto, "mes", 1, 12)?;
            let referencia = data(objeto, "referencia")?;
            (
                MetodoHttp::Get,
                format!(
                    "/api/v1/relatorios/mensal?ano={}&mes={}&referencia={}",
                    ano,
                    mes,
                    codificar(referencia)
                ),
                None,
            )
        }
        OperacaoIpc::ConsultarResumo => {
            validar_chaves(objeto, &["referencia"])?;
            let referencia = data(objeto, "referencia")?;
            (
                MetodoHttp::Get,
                format!("/api/v1/resumo?referencia={}", codificar(referencia)),
                None,
            )
        }
        OperacaoIpc::ConsultarVisaoGeral => {
            validar_chaves(objeto, &["referencia"])?;
            let referencia = data(objeto, "referencia")?;
            (
                MetodoHttp::Get,
                format!("/api/v1/visao-geral?referencia={}", codificar(referencia)),
                None,
            )
        }
        OperacaoIpc::CadastrarVenda => {
            validar_corpo(
                objeto,
                &[
                    "nome",
                    "cpf",
                    "telefone",
                    "descricao",
                    "dataVenda",
                    "valorTotalCentavos",
                    "quantidadeParcelas",
                    "referencia",
                    "revisaoEsperada",
                    "entrada",
                ],
                &[
                    "nome",
                    "cpf",
                    "telefone",
                    "dataVenda",
                    "valorTotalCentavos",
                    "quantidadeParcelas",
                    "referencia",
                    "revisaoEsperada",
                ],
            )?;
            validar_data_cadastro(objeto)?;
            validar_texto_opcional(objeto, "descricao")?;
            validar_valor(objeto, "valorTotalCentavos")?;
            inteiro(objeto, "quantidadeParcelas", 1, i64::MAX)?;
            validar_revisao(objeto)?;
            if let Some(entrada) = objeto.get("entrada") {
                if !entrada.is_null() {
                    let entrada = entrada.as_object().ok_or(ErroIpc)?;
                    validar_corpo(
                        entrada,
                        &["valorCentavos", "forma"],
                        &["valorCentavos", "forma"],
                    )?;
                    validar_valor(entrada, "valorCentavos")?;
                    validar_forma(entrada, "forma")?;
                }
            }
            (
                MetodoHttp::Post,
                "/api/v1/vendas".to_owned(),
                Some(pedido.dados.clone()),
            )
        }
        OperacaoIpc::EditarCliente => {
            validar_corpo(
                objeto,
                &[
                    "vendaId",
                    "nome",
                    "cpf",
                    "telefone",
                    "descricao",
                    "referencia",
                    "revisaoEsperada",
                ],
                &[
                    "vendaId",
                    "nome",
                    "cpf",
                    "telefone",
                    "referencia",
                    "revisaoEsperada",
                ],
            )?;
            identificador(objeto, "vendaId")?;
            texto(objeto, "nome")?;
            validar_texto_opcional(objeto, "cpf")?;
            validar_texto_opcional(objeto, "telefone")?;
            validar_texto_opcional(objeto, "descricao")?;
            data(objeto, "referencia")?;
            validar_revisao(objeto)?;
            (
                MetodoHttp::Put,
                "/api/v1/vendas/cliente".to_owned(),
                Some(pedido.dados.clone()),
            )
        }
        OperacaoIpc::AlterarStatus => {
            validar_corpo(
                objeto,
                &["vendaId", "novoStatus", "referencia", "revisaoEsperada"],
                &["vendaId", "novoStatus", "referencia", "revisaoEsperada"],
            )?;
            identificador(objeto, "vendaId")?;
            if !["Ativo", "Inativo", "Prejuizo"].contains(&texto(objeto, "novoStatus")?) {
                return Err(ErroIpc);
            }
            data(objeto, "referencia")?;
            validar_revisao(objeto)?;
            (
                MetodoHttp::Put,
                "/api/v1/vendas/status".to_owned(),
                Some(pedido.dados.clone()),
            )
        }
        OperacaoIpc::RegistrarPagamento => {
            validar_corpo(
                objeto,
                &[
                    "vendaId",
                    "parcelaId",
                    "valorRecebidoCentavos",
                    "data",
                    "forma",
                    "observacao",
                    "referencia",
                    "revisaoEsperada",
                ],
                &[
                    "vendaId",
                    "parcelaId",
                    "valorRecebidoCentavos",
                    "data",
                    "forma",
                    "referencia",
                    "revisaoEsperada",
                ],
            )?;
            identificador(objeto, "vendaId")?;
            identificador(objeto, "parcelaId")?;
            validar_valor(objeto, "valorRecebidoCentavos")?;
            data(objeto, "data")?;
            validar_forma(objeto, "forma")?;
            validar_texto_opcional(objeto, "observacao")?;
            data(objeto, "referencia")?;
            validar_revisao(objeto)?;
            (
                MetodoHttp::Post,
                "/api/v1/recebimentos".to_owned(),
                Some(pedido.dados.clone()),
            )
        }
        OperacaoIpc::CorrigirPagamento => {
            validar_corpo(
                objeto,
                &[
                    "vendaId",
                    "recebimentoId",
                    "valorRecebidoCentavos",
                    "data",
                    "forma",
                    "observacao",
                    "referencia",
                    "revisaoEsperada",
                ],
                &[
                    "vendaId",
                    "recebimentoId",
                    "valorRecebidoCentavos",
                    "data",
                    "forma",
                    "referencia",
                    "revisaoEsperada",
                ],
            )?;
            identificador(objeto, "vendaId")?;
            identificador(objeto, "recebimentoId")?;
            validar_valor(objeto, "valorRecebidoCentavos")?;
            data(objeto, "data")?;
            validar_forma(objeto, "forma")?;
            validar_texto_opcional(objeto, "observacao")?;
            data(objeto, "referencia")?;
            validar_revisao(objeto)?;
            (
                MetodoHttp::Put,
                "/api/v1/recebimentos".to_owned(),
                Some(pedido.dados.clone()),
            )
        }
    };

    Ok(RequisicaoIpc {
        metodo,
        caminho,
        corpo,
    })
}

fn validar_corpo(
    objeto: &serde_json::Map<String, Value>,
    permitidas: &[&str],
    obrigatorias: &[&str],
) -> Result<(), ErroIpc> {
    if objeto
        .keys()
        .any(|chave| !permitidas.contains(&chave.as_str()))
    {
        return Err(ErroIpc);
    }
    if obrigatorias
        .iter()
        .any(|chave| !objeto.contains_key(*chave))
    {
        return Err(ErroIpc);
    }
    Ok(())
}

fn validar_chaves(
    objeto: &serde_json::Map<String, Value>,
    permitidas: &[&str],
) -> Result<(), ErroIpc> {
    if objeto
        .keys()
        .any(|chave| !permitidas.contains(&chave.as_str()))
    {
        return Err(ErroIpc);
    }
    if permitidas.iter().any(|chave| !objeto.contains_key(*chave)) {
        return Err(ErroIpc);
    }
    Ok(())
}

fn texto<'a>(objeto: &'a serde_json::Map<String, Value>, chave: &str) -> Result<&'a str, ErroIpc> {
    objeto.get(chave).and_then(Value::as_str).ok_or(ErroIpc)
}

fn identificador<'a>(
    objeto: &'a serde_json::Map<String, Value>,
    chave: &str,
) -> Result<&'a str, ErroIpc> {
    let valor = texto(objeto, chave)?;
    if valor.is_empty() || valor.chars().any(char::is_control) {
        return Err(ErroIpc);
    }
    Ok(valor)
}

fn data<'a>(objeto: &'a serde_json::Map<String, Value>, chave: &str) -> Result<&'a str, ErroIpc> {
    let valor = texto(objeto, chave)?;
    if !data_iso_valida(valor) {
        return Err(ErroIpc);
    }
    Ok(valor)
}

fn data_iso_valida(valor: &str) -> bool {
    let partes = valor.split('-').collect::<Vec<_>>();
    if partes.len() != 3 || partes[0].len() != 4 || partes[1].len() != 2 || partes[2].len() != 2 {
        return false;
    }
    let Ok(ano) = partes[0].parse::<u32>() else {
        return false;
    };
    let Ok(mes) = partes[1].parse::<u32>() else {
        return false;
    };
    let Ok(dia) = partes[2].parse::<u32>() else {
        return false;
    };
    if ano == 0 || !(1..=12).contains(&mes) {
        return false;
    }
    let bissexto = ano % 4 == 0 && (ano % 100 != 0 || ano % 400 == 0);
    let dias = match mes {
        2 if bissexto => 29,
        2 => 28,
        4 | 6 | 9 | 11 => 30,
        _ => 31,
    };
    (1..=dias).contains(&dia)
}

fn inteiro(
    objeto: &serde_json::Map<String, Value>,
    chave: &str,
    minimo: i64,
    maximo: i64,
) -> Result<i64, ErroIpc> {
    let valor = objeto.get(chave).and_then(Value::as_i64).ok_or(ErroIpc)?;
    if !(minimo..=maximo).contains(&valor) {
        return Err(ErroIpc);
    }
    Ok(valor)
}

fn validar_valor(objeto: &serde_json::Map<String, Value>, chave: &str) -> Result<(), ErroIpc> {
    inteiro(objeto, chave, 0, i64::MAX).map(|_| ())
}

fn validar_revisao(objeto: &serde_json::Map<String, Value>) -> Result<(), ErroIpc> {
    let valor = texto(objeto, "revisaoEsperada")?;
    if valor.is_empty()
        || (valor.len() > 1 && valor.starts_with('0'))
        || !valor.bytes().all(|b| b.is_ascii_digit())
    {
        return Err(ErroIpc);
    }
    let numero = valor.parse::<u64>().map_err(|_| ErroIpc)?;
    if numero > i64::MAX as u64 {
        return Err(ErroIpc);
    }
    Ok(())
}

fn validar_forma(objeto: &serde_json::Map<String, Value>, chave: &str) -> Result<(), ErroIpc> {
    if ["Dinheiro", "Pix", "CartaoDebito", "CartaoCredito"].contains(&texto(objeto, chave)?) {
        Ok(())
    } else {
        Err(ErroIpc)
    }
}

fn validar_texto_opcional(
    objeto: &serde_json::Map<String, Value>,
    chave: &str,
) -> Result<(), ErroIpc> {
    match objeto.get(chave) {
        None | Some(Value::Null) | Some(Value::String(_)) => Ok(()),
        _ => Err(ErroIpc),
    }
}

fn validar_data_cadastro(objeto: &serde_json::Map<String, Value>) -> Result<(), ErroIpc> {
    for chave in ["dataVenda", "referencia"] {
        data(objeto, chave)?;
    }
    texto(objeto, "nome")?;
    texto(objeto, "cpf")?;
    texto(objeto, "telefone")?;
    Ok(())
}

fn codificar(valor: &str) -> String {
    let mut resultado = String::with_capacity(valor.len());
    for byte in valor.bytes() {
        if byte.is_ascii_alphanumeric() || matches!(byte, b'-' | b'.' | b'_' | b'~') {
            resultado.push(byte as char);
        } else {
            resultado.push_str(&format!("%{byte:02X}"));
        }
    }
    resultado
}

#[cfg(test)]
mod tests {
    use super::*;

    fn pedido(operacao: &str, dados: &str) -> PedidoIpc {
        PedidoIpc {
            operacao: operacao.to_owned(),
            dados: dados.to_owned(),
        }
    }

    #[test]
    fn allowlist_mapeia_apenas_as_doze_operacoes_comerciais_existentes() {
        let operacoes = [
            "consultar_sessao",
            "consultar_colecao",
            "consultar_venda",
            "consultar_periodo",
            "consultar_relatorio_mensal",
            "consultar_resumo",
            "consultar_visao_geral",
            "cadastrar_venda",
            "editar_cliente",
            "alterar_status",
            "registrar_pagamento",
            "corrigir_pagamento",
        ];
        assert_eq!(
            operacoes
                .iter()
                .filter(|op| OperacaoIpc::from_str(op).is_ok())
                .count(),
            12
        );
        for proibida in [
            "url",
            "http",
            "shell",
            "filesystem",
            "proxy",
            "health",
            "backup",
            "restaurar",
            "consultar_sessao?url=x",
        ] {
            assert!(OperacaoIpc::from_str(proibida).is_err(), "{proibida}");
        }
    }

    #[test]
    fn matriz_completa_usa_somente_metodos_e_rotas_publicados() {
        let casos = [
            ("consultar_sessao", "{}", MetodoHttp::Get, "/api/v1/sessao"),
            (
                "consultar_colecao",
                r#"{"colecao":"Abertas","referencia":"2027-02-01"}"#,
                MetodoHttp::Get,
                "/api/v1/vendas?colecao=Abertas&referencia=2027-02-01",
            ),
            (
                "consultar_venda",
                r#"{"vendaId":"v1","referencia":"2027-02-01"}"#,
                MetodoHttp::Get,
                "/api/v1/vendas/detalhe?vendaId=v1&referencia=2027-02-01",
            ),
            (
                "consultar_periodo",
                r#"{"inicio":"2027-01-01","fim":"2027-02-01","referencia":"2027-02-01"}"#,
                MetodoHttp::Get,
                "/api/v1/periodo?inicio=2027-01-01&fim=2027-02-01&referencia=2027-02-01",
            ),
            (
                "consultar_relatorio_mensal",
                r#"{"ano":2027,"mes":2,"referencia":"2027-02-01"}"#,
                MetodoHttp::Get,
                "/api/v1/relatorios/mensal?ano=2027&mes=2&referencia=2027-02-01",
            ),
            (
                "consultar_resumo",
                r#"{"referencia":"2027-02-01"}"#,
                MetodoHttp::Get,
                "/api/v1/resumo?referencia=2027-02-01",
            ),
            (
                "consultar_visao_geral",
                r#"{"referencia":"2027-02-01"}"#,
                MetodoHttp::Get,
                "/api/v1/visao-geral?referencia=2027-02-01",
            ),
            (
                "cadastrar_venda",
                r#"{"nome":"x","cpf":"x","telefone":"x","dataVenda":"2027-01-01","valorTotalCentavos":100,"quantidadeParcelas":1,"referencia":"2027-02-01","revisaoEsperada":"0"}"#,
                MetodoHttp::Post,
                "/api/v1/vendas",
            ),
            (
                "editar_cliente",
                r#"{"vendaId":"v1","nome":"x","cpf":null,"telefone":null,"referencia":"2027-02-01","revisaoEsperada":"1"}"#,
                MetodoHttp::Put,
                "/api/v1/vendas/cliente",
            ),
            (
                "alterar_status",
                r#"{"vendaId":"v1","novoStatus":"Inativo","referencia":"2027-02-01","revisaoEsperada":"1"}"#,
                MetodoHttp::Put,
                "/api/v1/vendas/status",
            ),
            (
                "registrar_pagamento",
                r#"{"vendaId":"v1","parcelaId":"p1","valorRecebidoCentavos":100,"data":"2027-02-01","forma":"Pix","referencia":"2027-02-01","revisaoEsperada":"1"}"#,
                MetodoHttp::Post,
                "/api/v1/recebimentos",
            ),
            (
                "corrigir_pagamento",
                r#"{"vendaId":"v1","recebimentoId":"r1","valorRecebidoCentavos":100,"data":"2027-02-01","forma":"Pix","referencia":"2027-02-01","revisaoEsperada":"1"}"#,
                MetodoHttp::Put,
                "/api/v1/recebimentos",
            ),
        ];

        for (operacao, dados, metodo, caminho) in casos {
            let requisicao =
                mapear_pedido(&pedido(operacao, dados)).unwrap_or_else(|_| panic!("{operacao}"));
            assert_eq!(requisicao.metodo, metodo, "{operacao}");
            assert_eq!(requisicao.caminho, caminho, "{operacao}");
        }
    }

    #[test]
    fn consulta_codifica_id_e_recusa_query_reservada_ou_parametro_extra() {
        let detalhe = mapear_pedido(&pedido(
            "consultar_venda",
            r#"{"vendaId":"id /?x","referencia":"2027-02-01"}"#,
        ))
        .unwrap();
        assert_eq!(detalhe.metodo, MetodoHttp::Get);
        assert_eq!(
            detalhe.caminho,
            "/api/v1/vendas/detalhe?vendaId=id%20%2F%3Fx&referencia=2027-02-01"
        );
        assert!(
            mapear_pedido(&pedido(
                "consultar_venda",
                r#"{"vendaId":"x","referencia":"2027-02-01","url":"http://host"}"#
            ))
            .is_err()
        );
        assert!(
            mapear_pedido(&pedido(
                "consultar_venda",
                r#"{"vendaId":"x","referencia":"2027-02-01","porta":1}"#
            ))
            .is_err()
        );
        assert!(
            mapear_pedido(&pedido(
                "consultar_venda",
                r#"{"vendaId":"x","referencia":"2027-02-01","header":"Authorization"}"#
            ))
            .is_err()
        );
    }

    #[test]
    fn rejeita_caminho_comando_corpo_desconhecido_e_financeiro_nao_inteiro_antes_de_io() {
        assert!(mapear_pedido(&pedido("../api/v1/vendas", "{}")).is_err());
        assert!(mapear_pedido(&pedido("cadastrar_venda", r#"{"nome":"x","cpf":"x","telefone":"x","dataVenda":"2027-02-01","valorTotalCentavos":1.5,"quantidadeParcelas":1,"referencia":"2027-02-01","revisaoEsperada":"0"}"#)).is_err());
        assert!(mapear_pedido(&pedido("cadastrar_venda", r#"{"nome":"x","cpf":"x","telefone":"x","dataVenda":"2027-02-01","valorTotalCentavos":100,"quantidadeParcelas":1,"referencia":"2027-02-01","revisaoEsperada":"0","url":"http://localhost"}"#)).is_err());
    }

    #[test]
    fn corpo_financeiro_validado_e_encaminhado_sem_transformacao() {
        let corpo = r#"{"vendaId":"venda-1","parcelaId":"parcela-2","valorRecebidoCentavos":9007199254740993,"data":"2027-02-01","forma":"Pix","observacao":null,"referencia":"2027-02-01","revisaoEsperada":"9223372036854775807"}"#;
        let requisicao = mapear_pedido(&pedido("registrar_pagamento", corpo)).unwrap();
        assert_eq!(requisicao.metodo, MetodoHttp::Post);
        assert_eq!(requisicao.caminho, "/api/v1/recebimentos");
        assert_eq!(requisicao.corpo.as_deref(), Some(corpo));
    }
}
