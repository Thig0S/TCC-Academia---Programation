using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class DadosPlanilhaV2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_LotesImportacao_VersaoFormato",
                table: "LotesImportacao");

            migrationBuilder.AddColumn<string>(
                name: "DigestManifestoSha256",
                table: "LotesImportacao",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EscopoSelecao",
                table: "LotesImportacao",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Finalidade",
                table: "LotesImportacao",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HashFonteSha256",
                table: "LotesImportacao",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OrigensFisicasImportacaoV2",
                columns: table => new
                {
                    LoteId = table.Column<string>(type: "TEXT", nullable: false, collation: "BINARY"),
                    AbaOriginal = table.Column<string>(type: "TEXT", nullable: false),
                    LinhaOriginal = table.Column<int>(type: "INTEGER", nullable: false),
                    Decisao = table.Column<string>(type: "TEXT", nullable: false),
                    JustificativaCodigo = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrigensFisicasImportacaoV2", x => new { x.LoteId, x.AbaOriginal, x.LinhaOriginal });
                    table.CheckConstraint("CK_OrigensFisicasImportacaoV2_Aba", "\"AbaOriginal\" IN ('ControlePorFora', 'PrejuizosParaLancamento2026', 'PrejuizosJaLancados', 'JaEncerrados')");
                    table.CheckConstraint("CK_OrigensFisicasImportacaoV2_Decisao", "\"Decisao\" IN ('Incluir', 'DuplicataConferida', 'NaoFinanceira')");
                    table.CheckConstraint("CK_OrigensFisicasImportacaoV2_Justificativa", "(\"Decisao\" = 'NaoFinanceira' AND \"JustificativaCodigo\" IS NOT NULL AND length(\"JustificativaCodigo\") > 0) OR (\"Decisao\" <> 'NaoFinanceira' AND \"JustificativaCodigo\" IS NULL)");
                    table.CheckConstraint("CK_OrigensFisicasImportacaoV2_Linha", "\"LinhaOriginal\" > 0");
                    table.ForeignKey(
                        name: "FK_OrigensFisicasImportacaoV2_LotesImportacao",
                        column: x => x.LoteId,
                        principalTable: "LotesImportacao",
                        principalColumn: "LoteId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TotaisLoteImportacaoV2",
                columns: table => new
                {
                    LoteId = table.Column<string>(type: "TEXT", nullable: false, collation: "BINARY"),
                    Escopo = table.Column<string>(type: "TEXT", nullable: false),
                    CodigoEscopo = table.Column<string>(type: "TEXT", nullable: false),
                    LinhasOriginaisConferidas = table.Column<int>(type: "INTEGER", nullable: true),
                    QuantidadeVendas = table.Column<long>(type: "INTEGER", nullable: false),
                    QuantidadeParcelas = table.Column<long>(type: "INTEGER", nullable: false),
                    QuantidadeRecebimentos = table.Column<long>(type: "INTEGER", nullable: false),
                    TotalBaseCentavos = table.Column<long>(type: "INTEGER", nullable: false),
                    TotalRecebidoDatadoCentavos = table.Column<long>(type: "INTEGER", nullable: false),
                    TotalRecebidoSemDataCentavos = table.Column<long>(type: "INTEGER", nullable: false),
                    TotalAcrescimosCentavos = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TotaisLoteImportacaoV2", x => new { x.LoteId, x.Escopo, x.CodigoEscopo });
                    table.CheckConstraint("CK_TotaisLoteImportacaoV2_EscopoCodigo", "(\"Escopo\" = 'Global' AND \"CodigoEscopo\" = 'GLOBAL') OR (\"Escopo\" = 'Aba' AND \"CodigoEscopo\" IN ('ControlePorFora', 'PrejuizosParaLancamento2026', 'PrejuizosJaLancados', 'JaEncerrados')) OR (\"Escopo\" = 'Status' AND \"CodigoEscopo\" IN ('Ativo', 'Prejuizo'))");
                    table.CheckConstraint("CK_TotaisLoteImportacaoV2_Linhas", "(\"Escopo\" = 'Aba' AND \"LinhasOriginaisConferidas\" IS NOT NULL AND \"LinhasOriginaisConferidas\" >= 0) OR (\"Escopo\" IN ('Global', 'Status') AND \"LinhasOriginaisConferidas\" IS NULL)");
                    table.CheckConstraint("CK_TotaisLoteImportacaoV2_Quantidades", "\"QuantidadeVendas\" BETWEEN 0 AND 100000 AND \"QuantidadeParcelas\" BETWEEN 0 AND 100000 AND \"QuantidadeRecebimentos\" BETWEEN 0 AND 100000");
                    table.CheckConstraint("CK_TotaisLoteImportacaoV2_Valores", "\"TotalBaseCentavos\" BETWEEN 0 AND 9007199254740991 AND \"TotalRecebidoDatadoCentavos\" BETWEEN 0 AND 9007199254740991 AND \"TotalRecebidoSemDataCentavos\" BETWEEN 0 AND 9007199254740991 AND \"TotalAcrescimosCentavos\" BETWEEN 0 AND 9007199254740991");
                    table.ForeignKey(
                        name: "FK_TotaisLoteImportacaoV2_LotesImportacao",
                        column: x => x.LoteId,
                        principalTable: "LotesImportacao",
                        principalColumn: "LoteId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VinculosOrigensImportacaoV2",
                columns: table => new
                {
                    LoteId = table.Column<string>(type: "TEXT", nullable: false, collation: "BINARY"),
                    AbaOriginal = table.Column<string>(type: "TEXT", nullable: false),
                    LinhaOriginal = table.Column<int>(type: "INTEGER", nullable: false),
                    TipoRegistro = table.Column<string>(type: "TEXT", nullable: false),
                    EntidadeOrigemId = table.Column<string>(type: "TEXT", nullable: false, collation: "BINARY"),
                    Papel = table.Column<string>(type: "TEXT", nullable: false),
                    AbaCanonica = table.Column<string>(type: "TEXT", nullable: false),
                    LinhaCanonica = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VinculosOrigensImportacaoV2", x => new { x.LoteId, x.AbaOriginal, x.LinhaOriginal, x.TipoRegistro, x.EntidadeOrigemId, x.Papel });
                    table.CheckConstraint("CK_VinculosOrigensImportacaoV2_Abas", "\"AbaOriginal\" IN ('ControlePorFora', 'PrejuizosParaLancamento2026', 'PrejuizosJaLancados', 'JaEncerrados') AND \"AbaCanonica\" IN ('ControlePorFora', 'PrejuizosParaLancamento2026', 'PrejuizosJaLancados', 'JaEncerrados')");
                    table.CheckConstraint("CK_VinculosOrigensImportacaoV2_Coordenadas", "\"LinhaOriginal\" > 0 AND \"LinhaCanonica\" > 0");
                    table.CheckConstraint("CK_VinculosOrigensImportacaoV2_Entidade", "length(\"EntidadeOrigemId\") > 0");
                    table.CheckConstraint("CK_VinculosOrigensImportacaoV2_Papel", "\"Papel\" IN ('Canonica', 'Relacionada', 'Duplicata')");
                    table.CheckConstraint("CK_VinculosOrigensImportacaoV2_Tipo", "\"TipoRegistro\" IN ('Venda', 'Parcela', 'Recebimento')");
                    table.ForeignKey(
                        name: "FK_VinculosOrigensImportacaoV2_Origem",
                        columns: x => new { x.LoteId, x.AbaOriginal, x.LinhaOriginal },
                        principalTable: "OrigensFisicasImportacaoV2",
                        principalColumns: new[] { "LoteId", "AbaOriginal", "LinhaOriginal" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VinculosOrigensImportacaoV2_OrigemCanonica",
                        columns: x => new { x.LoteId, x.AbaCanonica, x.LinhaCanonica },
                        principalTable: "OrigensFisicasImportacaoV2",
                        principalColumns: new[] { "LoteId", "AbaOriginal", "LinhaOriginal" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_LotesImportacao_MetadataVersao",
                table: "LotesImportacao",
                sql: "(\"VersaoFormato\" = 1 AND \"Finalidade\" IS NULL AND \"EscopoSelecao\" IS NULL AND \"HashFonteSha256\" IS NULL AND \"DigestManifestoSha256\" IS NULL) OR (\"VersaoFormato\" = 2 AND \"Finalidade\" = 'Avaliacao' AND \"EscopoSelecao\" IN ('Parcial', 'Integral') AND \"HashFonteSha256\" IS NOT NULL AND \"DigestManifestoSha256\" IS NOT NULL AND length(\"HashFonteSha256\") = 64 AND \"HashFonteSha256\" NOT GLOB '*[^0-9a-f]*' AND length(\"DigestManifestoSha256\") = 64 AND \"DigestManifestoSha256\" NOT GLOB '*[^0-9a-f]*')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_LotesImportacao_VersaoFormato",
                table: "LotesImportacao",
                sql: "\"VersaoFormato\" IN (1, 2)");

            migrationBuilder.CreateIndex(
                name: "IX_VinculosOrigensImportacaoV2_Canonica",
                table: "VinculosOrigensImportacaoV2",
                columns: new[] { "LoteId", "AbaCanonica", "LinhaCanonica" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException(
                "A migration v2 não pode ser revertida sem descartar metadados e vínculos; restaure um backup verificado com a versão compatível.");
    }
}
