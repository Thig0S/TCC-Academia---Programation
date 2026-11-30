using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Entidades;

namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Configuracoes;

internal sealed class OrigemFisicaImportacaoV2Configuracao : IEntityTypeConfiguration<OrigemFisicaImportacaoV2Linha>
{
    public void Configure(EntityTypeBuilder<OrigemFisicaImportacaoV2Linha> builder)
    {
        builder.ToTable("OrigensFisicasImportacaoV2", tabela =>
        {
            tabela.HasCheckConstraint("CK_OrigensFisicasImportacaoV2_Aba", "\"AbaOriginal\" IN ('ControlePorFora', 'PrejuizosParaLancamento2026', 'PrejuizosJaLancados', 'JaEncerrados')");
            tabela.HasCheckConstraint("CK_OrigensFisicasImportacaoV2_Linha", "\"LinhaOriginal\" > 0");
            tabela.HasCheckConstraint("CK_OrigensFisicasImportacaoV2_Decisao", "\"Decisao\" IN ('Incluir', 'DuplicataConferida', 'NaoFinanceira')");
            tabela.HasCheckConstraint("CK_OrigensFisicasImportacaoV2_Justificativa", "(\"Decisao\" = 'NaoFinanceira' AND \"JustificativaCodigo\" IS NOT NULL AND length(\"JustificativaCodigo\") > 0) OR (\"Decisao\" <> 'NaoFinanceira' AND \"JustificativaCodigo\" IS NULL)");
        });

        builder.HasKey(linha => new { linha.LoteId, linha.AbaOriginal, linha.LinhaOriginal })
            .HasName("PK_OrigensFisicasImportacaoV2");
        builder.Property(linha => linha.LoteId).HasColumnType("TEXT").UseCollation("BINARY");
        builder.Property(linha => linha.AbaOriginal).HasColumnType("TEXT");
        builder.Property(linha => linha.LinhaOriginal).HasColumnType("INTEGER");
        builder.Property(linha => linha.Decisao).HasColumnType("TEXT");
        builder.Property(linha => linha.JustificativaCodigo).HasColumnType("TEXT");
        builder.HasOne<LoteImportacaoLinha>().WithMany().HasForeignKey(linha => linha.LoteId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_OrigensFisicasImportacaoV2_LotesImportacao");
    }
}
