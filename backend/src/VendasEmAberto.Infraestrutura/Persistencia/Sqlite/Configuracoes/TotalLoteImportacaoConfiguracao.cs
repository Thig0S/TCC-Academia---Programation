using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Entidades;

namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Configuracoes;

internal sealed class TotalLoteImportacaoConfiguracao : IEntityTypeConfiguration<TotalLoteImportacaoLinha>
{
    public void Configure(EntityTypeBuilder<TotalLoteImportacaoLinha> builder)
    {
        builder.ToTable("TotaisLoteImportacao", tabela =>
        {
            tabela.HasCheckConstraint(
                "CK_TotaisLoteImportacao_EscopoCodigo",
                "(\"Escopo\" = 'Global' AND \"CodigoEscopo\" = 'GLOBAL') OR " +
                "(\"Escopo\" = 'Aba' AND \"CodigoEscopo\" IN " +
                "('ControlePorFora', 'PrejuizosParaLancamento2026', 'PrejuizosJaLancados', 'JaEncerrados')) OR " +
                "(\"Escopo\" = 'Status' AND \"CodigoEscopo\" IN ('Ativo', 'Prejuizo'))");
            tabela.HasCheckConstraint(
                "CK_TotaisLoteImportacao_LinhasConferidas",
                "(\"Escopo\" = 'Aba' AND \"LinhasOriginaisConferidas\" IS NOT NULL AND " +
                "\"LinhasOriginaisConferidas\" > 0) OR " +
                "(\"Escopo\" IN ('Global', 'Status') AND \"LinhasOriginaisConferidas\" IS NULL)");
            tabela.HasCheckConstraint(
                "CK_TotaisLoteImportacao_Quantidades",
                "\"QuantidadeVendas\" BETWEEN 0 AND 100000 AND " +
                "\"QuantidadeParcelas\" BETWEEN 0 AND 100000 AND " +
                "\"QuantidadeRecebimentos\" BETWEEN 0 AND 100000");
            tabela.HasCheckConstraint(
                "CK_TotaisLoteImportacao_Valores",
                "\"TotalBaseCentavos\" BETWEEN 0 AND 9007199254740991 AND " +
                "\"TotalRecebidoDatadoCentavos\" BETWEEN 0 AND 9007199254740991 AND " +
                "\"TotalRecebidoSemDataCentavos\" BETWEEN 0 AND 9007199254740991 AND " +
                "\"TotalAcrescimosCentavos\" BETWEEN 0 AND 9007199254740991");
        });

        builder.HasKey(total => new { total.LoteId, total.Escopo, total.CodigoEscopo })
            .HasName("PK_TotaisLoteImportacao");

        builder.Property(total => total.LoteId)
            .HasColumnType("TEXT")
            .UseCollation("BINARY");
        builder.Property(total => total.Escopo).HasColumnType("TEXT");
        builder.Property(total => total.CodigoEscopo).HasColumnType("TEXT");
        builder.Property(total => total.LinhasOriginaisConferidas).HasColumnType("INTEGER");
        builder.Property(total => total.QuantidadeVendas).HasColumnType("INTEGER");
        builder.Property(total => total.QuantidadeParcelas).HasColumnType("INTEGER");
        builder.Property(total => total.QuantidadeRecebimentos).HasColumnType("INTEGER");
        builder.Property(total => total.TotalBaseCentavos).HasColumnType("INTEGER");
        builder.Property(total => total.TotalRecebidoDatadoCentavos).HasColumnType("INTEGER");
        builder.Property(total => total.TotalRecebidoSemDataCentavos).HasColumnType("INTEGER");
        builder.Property(total => total.TotalAcrescimosCentavos).HasColumnType("INTEGER");

        builder.HasOne<LoteImportacaoLinha>()
            .WithMany()
            .HasForeignKey(total => total.LoteId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TotaisLoteImportacao_LotesImportacao_LoteId");
    }
}
