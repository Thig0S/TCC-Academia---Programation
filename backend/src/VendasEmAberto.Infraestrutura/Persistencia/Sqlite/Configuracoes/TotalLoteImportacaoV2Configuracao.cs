using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Entidades;

namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Configuracoes;

internal sealed class TotalLoteImportacaoV2Configuracao : IEntityTypeConfiguration<TotalLoteImportacaoV2Linha>
{
    public void Configure(EntityTypeBuilder<TotalLoteImportacaoV2Linha> builder)
    {
        builder.ToTable("TotaisLoteImportacaoV2", tabela =>
        {
            tabela.HasCheckConstraint("CK_TotaisLoteImportacaoV2_EscopoCodigo", "(\"Escopo\" = 'Global' AND \"CodigoEscopo\" = 'GLOBAL') OR (\"Escopo\" = 'Aba' AND \"CodigoEscopo\" IN ('ControlePorFora', 'PrejuizosParaLancamento2026', 'PrejuizosJaLancados', 'JaEncerrados')) OR (\"Escopo\" = 'Status' AND \"CodigoEscopo\" IN ('Ativo', 'Prejuizo'))");
            tabela.HasCheckConstraint("CK_TotaisLoteImportacaoV2_Linhas", "(\"Escopo\" = 'Aba' AND \"LinhasOriginaisConferidas\" IS NOT NULL AND \"LinhasOriginaisConferidas\" >= 0) OR (\"Escopo\" IN ('Global', 'Status') AND \"LinhasOriginaisConferidas\" IS NULL)");
            tabela.HasCheckConstraint("CK_TotaisLoteImportacaoV2_Quantidades", "\"QuantidadeVendas\" BETWEEN 0 AND 100000 AND \"QuantidadeParcelas\" BETWEEN 0 AND 100000 AND \"QuantidadeRecebimentos\" BETWEEN 0 AND 100000");
            tabela.HasCheckConstraint("CK_TotaisLoteImportacaoV2_Valores", "\"TotalBaseCentavos\" BETWEEN 0 AND 9007199254740991 AND \"TotalRecebidoDatadoCentavos\" BETWEEN 0 AND 9007199254740991 AND \"TotalRecebidoSemDataCentavos\" BETWEEN 0 AND 9007199254740991 AND \"TotalAcrescimosCentavos\" BETWEEN 0 AND 9007199254740991");
        });
        builder.HasKey(linha => new { linha.LoteId, linha.Escopo, linha.CodigoEscopo }).HasName("PK_TotaisLoteImportacaoV2");
        builder.Property(linha => linha.LoteId).HasColumnType("TEXT").UseCollation("BINARY");
        builder.Property(linha => linha.Escopo).HasColumnType("TEXT");
        builder.Property(linha => linha.CodigoEscopo).HasColumnType("TEXT");
        builder.Property(linha => linha.LinhasOriginaisConferidas).HasColumnType("INTEGER");
        builder.Property(linha => linha.QuantidadeVendas).HasColumnType("INTEGER");
        builder.Property(linha => linha.QuantidadeParcelas).HasColumnType("INTEGER");
        builder.Property(linha => linha.QuantidadeRecebimentos).HasColumnType("INTEGER");
        builder.Property(linha => linha.TotalBaseCentavos).HasColumnType("INTEGER");
        builder.Property(linha => linha.TotalRecebidoDatadoCentavos).HasColumnType("INTEGER");
        builder.Property(linha => linha.TotalRecebidoSemDataCentavos).HasColumnType("INTEGER");
        builder.Property(linha => linha.TotalAcrescimosCentavos).HasColumnType("INTEGER");
        builder.HasOne<LoteImportacaoLinha>().WithMany().HasForeignKey(linha => linha.LoteId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_TotaisLoteImportacaoV2_LotesImportacao");
    }
}
