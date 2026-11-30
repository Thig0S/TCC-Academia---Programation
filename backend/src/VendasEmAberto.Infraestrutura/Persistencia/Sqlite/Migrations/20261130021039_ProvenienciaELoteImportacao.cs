using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class ProvenienciaELoteImportacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Recebimentos_Origem",
                table: "Recebimentos");

            migrationBuilder.AlterColumn<string>(
                name: "ClienteTelefone",
                table: "Vendas",
                type: "TEXT",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "TEXT");

            migrationBuilder.AlterColumn<string>(
                name: "ClienteCpf",
                table: "Vendas",
                type: "TEXT",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "TEXT");

            migrationBuilder.AddColumn<int>(
                name: "Proveniencia",
                table: "Vendas",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<int>(
                name: "Forma",
                table: "Recebimentos",
                type: "INTEGER",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "INTEGER");

            migrationBuilder.AlterColumn<DateOnly>(
                name: "Data",
                table: "Recebimentos",
                type: "TEXT",
                nullable: true,
                oldClrType: typeof(DateOnly),
                oldType: "TEXT");

            migrationBuilder.AddColumn<int>(
                name: "Proveniencia",
                table: "Recebimentos",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "LotesImportacao",
                columns: table => new
                {
                    LoteId = table.Column<string>(type: "TEXT", nullable: false, collation: "BINARY"),
                    DigestSha256 = table.Column<string>(type: "TEXT", nullable: false),
                    VersaoFormato = table.Column<int>(type: "INTEGER", nullable: false),
                    DataReferencia = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    IdentificadorVersaoOrigem = table.Column<string>(type: "TEXT", nullable: false),
                    RevisaoConfirmada = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LotesImportacao", x => x.LoteId);
                    table.CheckConstraint("CK_LotesImportacao_DigestSha256", "length(\"DigestSha256\") = 64 AND \"DigestSha256\" NOT GLOB '*[^0-9a-f]*'");
                    table.CheckConstraint("CK_LotesImportacao_IdentificadorVersaoOrigem", "length(\"IdentificadorVersaoOrigem\") > 0");
                    table.CheckConstraint("CK_LotesImportacao_LoteId", "length(\"LoteId\") > 0");
                    table.CheckConstraint("CK_LotesImportacao_RevisaoConfirmada", "\"RevisaoConfirmada\" > 0");
                    table.CheckConstraint("CK_LotesImportacao_VersaoFormato", "\"VersaoFormato\" = 1");
                });

            migrationBuilder.CreateTable(
                name: "MapeamentosOrigem",
                columns: table => new
                {
                    LoteId = table.Column<string>(type: "TEXT", nullable: false, collation: "BINARY"),
                    IdOrigem = table.Column<string>(type: "TEXT", nullable: false, collation: "BINARY"),
                    TipoRegistro = table.Column<int>(type: "INTEGER", nullable: false),
                    IdInterno = table.Column<string>(type: "TEXT", nullable: false, collation: "BINARY")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MapeamentosOrigem", x => new { x.LoteId, x.IdOrigem });
                    table.CheckConstraint("CK_MapeamentosOrigem_IdInterno", "length(\"IdInterno\") > 0");
                    table.CheckConstraint("CK_MapeamentosOrigem_IdOrigem", "length(\"IdOrigem\") > 0");
                    table.CheckConstraint("CK_MapeamentosOrigem_LoteId", "length(\"LoteId\") > 0");
                    table.CheckConstraint("CK_MapeamentosOrigem_TipoRegistro", "\"TipoRegistro\" IN (0, 1, 2)");
                    table.ForeignKey(
                        name: "FK_MapeamentosOrigem_Identificadores_IdInterno_TipoRegistro",
                        columns: x => new { x.IdInterno, x.TipoRegistro },
                        principalTable: "Identificadores",
                        principalColumns: new[] { "Id", "Tipo" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MapeamentosOrigem_LotesImportacao_LoteId",
                        column: x => x.LoteId,
                        principalTable: "LotesImportacao",
                        principalColumn: "LoteId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrigensImportacao",
                columns: table => new
                {
                    LoteId = table.Column<string>(type: "TEXT", nullable: false, collation: "BINARY"),
                    AbaOriginal = table.Column<string>(type: "TEXT", nullable: false),
                    LinhaOriginal = table.Column<int>(type: "INTEGER", nullable: false),
                    TipoRegistro = table.Column<string>(type: "TEXT", nullable: false),
                    VendaOrigemId = table.Column<string>(type: "TEXT", nullable: true, collation: "BINARY"),
                    ParcelaOrigemId = table.Column<string>(type: "TEXT", nullable: true, collation: "BINARY"),
                    RecebimentoOrigemId = table.Column<string>(type: "TEXT", nullable: true, collation: "BINARY"),
                    Decisao = table.Column<string>(type: "TEXT", nullable: false),
                    AbaCanonica = table.Column<string>(type: "TEXT", nullable: true),
                    LinhaCanonica = table.Column<int>(type: "INTEGER", nullable: true),
                    JustificativaCodigo = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrigensImportacao", x => new { x.LoteId, x.AbaOriginal, x.LinhaOriginal });
                    table.CheckConstraint("CK_OrigensImportacao_AbaOriginal", "\"AbaOriginal\" IN ('ControlePorFora', 'PrejuizosParaLancamento2026', 'PrejuizosJaLancados', 'JaEncerrados')");
                    table.CheckConstraint("CK_OrigensImportacao_Decisao", "\"Decisao\" IN ('Incluir', 'DuplicataConferida', 'NaoFinanceira')");
                    table.CheckConstraint("CK_OrigensImportacao_LinhaCanonica", "(\"AbaCanonica\" IS NULL AND \"LinhaCanonica\" IS NULL) OR (\"AbaCanonica\" IS NOT NULL AND \"LinhaCanonica\" IS NOT NULL AND \"LinhaCanonica\" > 0)");
                    table.CheckConstraint("CK_OrigensImportacao_LinhaOriginal", "\"LinhaOriginal\" > 0");
                    table.CheckConstraint("CK_OrigensImportacao_TipoRegistro", "\"TipoRegistro\" IN ('Venda', 'Parcela', 'Recebimento', 'Outro')");
                    table.ForeignKey(
                        name: "FK_OrigensImportacao_LotesImportacao_LoteId",
                        column: x => x.LoteId,
                        principalTable: "LotesImportacao",
                        principalColumn: "LoteId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TotaisLoteImportacao",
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
                    table.PrimaryKey("PK_TotaisLoteImportacao", x => new { x.LoteId, x.Escopo, x.CodigoEscopo });
                    table.CheckConstraint("CK_TotaisLoteImportacao_EscopoCodigo", "(\"Escopo\" = 'Global' AND \"CodigoEscopo\" = 'GLOBAL') OR (\"Escopo\" = 'Aba' AND \"CodigoEscopo\" IN ('ControlePorFora', 'PrejuizosParaLancamento2026', 'PrejuizosJaLancados', 'JaEncerrados')) OR (\"Escopo\" = 'Status' AND \"CodigoEscopo\" IN ('Ativo', 'Prejuizo'))");
                    table.CheckConstraint("CK_TotaisLoteImportacao_LinhasConferidas", "(\"Escopo\" = 'Aba' AND \"LinhasOriginaisConferidas\" IS NOT NULL AND \"LinhasOriginaisConferidas\" > 0) OR (\"Escopo\" IN ('Global', 'Status') AND \"LinhasOriginaisConferidas\" IS NULL)");
                    table.CheckConstraint("CK_TotaisLoteImportacao_Quantidades", "\"QuantidadeVendas\" BETWEEN 0 AND 100000 AND \"QuantidadeParcelas\" BETWEEN 0 AND 100000 AND \"QuantidadeRecebimentos\" BETWEEN 0 AND 100000");
                    table.CheckConstraint("CK_TotaisLoteImportacao_Valores", "\"TotalBaseCentavos\" BETWEEN 0 AND 9007199254740991 AND \"TotalRecebidoDatadoCentavos\" BETWEEN 0 AND 9007199254740991 AND \"TotalRecebidoSemDataCentavos\" BETWEEN 0 AND 9007199254740991 AND \"TotalAcrescimosCentavos\" BETWEEN 0 AND 9007199254740991");
                    table.ForeignKey(
                        name: "FK_TotaisLoteImportacao_LotesImportacao_LoteId",
                        column: x => x.LoteId,
                        principalTable: "LotesImportacao",
                        principalColumn: "LoteId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Vendas_ClienteCpf_Proveniencia",
                table: "Vendas",
                sql: "\"ClienteCpf\" IS NOT NULL OR \"Proveniencia\" = 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Vendas_ClienteTelefone_Proveniencia",
                table: "Vendas",
                sql: "\"ClienteTelefone\" IS NOT NULL OR \"Proveniencia\" = 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Vendas_Proveniencia",
                table: "Vendas",
                sql: "\"Proveniencia\" IN (0, 1)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Recebimentos_Data_Proveniencia",
                table: "Recebimentos",
                sql: "\"Data\" IS NOT NULL OR (\"Proveniencia\" = 1 AND \"Origem\" IN (0, 3))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Recebimentos_Forma_Proveniencia",
                table: "Recebimentos",
                sql: "\"Forma\" IS NOT NULL OR (\"Proveniencia\" = 1 AND \"Origem\" IN (0, 3))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Recebimentos_HistoricoImportado_Proveniencia",
                table: "Recebimentos",
                sql: "\"Origem\" <> 3 OR \"Proveniencia\" = 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Recebimentos_Origem",
                table: "Recebimentos",
                sql: "\"Origem\" IN (0, 1, 2, 3)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Recebimentos_Proveniencia",
                table: "Recebimentos",
                sql: "\"Proveniencia\" IN (0, 1)");

            migrationBuilder.CreateIndex(
                name: "IX_MapeamentosOrigem_IdInterno_TipoRegistro",
                table: "MapeamentosOrigem",
                columns: new[] { "IdInterno", "TipoRegistro" });

            migrationBuilder.CreateIndex(
                name: "UX_MapeamentosOrigem_LoteId_IdInterno",
                table: "MapeamentosOrigem",
                columns: new[] { "LoteId", "IdInterno" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException(
                "A migration de importação não pode ser revertida sem perder proveniência, ausências ou registros de lote; restaure um backup verificado com a versão compatível.");
    }
}
