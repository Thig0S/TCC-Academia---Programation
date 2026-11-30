using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Entidades;

namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Configuracoes;

internal sealed class OrigemImportacaoConfiguracao : IEntityTypeConfiguration<OrigemImportacaoLinha>
{
    public void Configure(EntityTypeBuilder<OrigemImportacaoLinha> builder)
    {
        builder.ToTable("OrigensImportacao", tabela =>
        {
            tabela.HasCheckConstraint(
                "CK_OrigensImportacao_AbaOriginal",
                "\"AbaOriginal\" IN " +
                "('ControlePorFora', 'PrejuizosParaLancamento2026', 'PrejuizosJaLancados', 'JaEncerrados')");
            tabela.HasCheckConstraint("CK_OrigensImportacao_LinhaOriginal", "\"LinhaOriginal\" > 0");
            tabela.HasCheckConstraint(
                "CK_OrigensImportacao_TipoRegistro",
                "\"TipoRegistro\" IN ('Venda', 'Parcela', 'Recebimento', 'Outro')");
            tabela.HasCheckConstraint(
                "CK_OrigensImportacao_Decisao",
                "\"Decisao\" IN ('Incluir', 'DuplicataConferida', 'NaoFinanceira')");
            tabela.HasCheckConstraint(
                "CK_OrigensImportacao_LinhaCanonica",
                "(\"AbaCanonica\" IS NULL AND \"LinhaCanonica\" IS NULL) OR " +
                "(\"AbaCanonica\" IS NOT NULL AND \"LinhaCanonica\" IS NOT NULL AND " +
                "\"LinhaCanonica\" > 0)");
        });

        builder.HasKey(origem => new { origem.LoteId, origem.AbaOriginal, origem.LinhaOriginal })
            .HasName("PK_OrigensImportacao");

        builder.Property(origem => origem.LoteId)
            .HasColumnType("TEXT")
            .UseCollation("BINARY");
        builder.Property(origem => origem.AbaOriginal).HasColumnType("TEXT");
        builder.Property(origem => origem.LinhaOriginal).HasColumnType("INTEGER");
        builder.Property(origem => origem.TipoRegistro).HasColumnType("TEXT");
        builder.Property(origem => origem.VendaOrigemId).HasColumnType("TEXT").UseCollation("BINARY");
        builder.Property(origem => origem.ParcelaOrigemId).HasColumnType("TEXT").UseCollation("BINARY");
        builder.Property(origem => origem.RecebimentoOrigemId).HasColumnType("TEXT").UseCollation("BINARY");
        builder.Property(origem => origem.Decisao).HasColumnType("TEXT");
        builder.Property(origem => origem.AbaCanonica).HasColumnType("TEXT");
        builder.Property(origem => origem.LinhaCanonica).HasColumnType("INTEGER");
        builder.Property(origem => origem.JustificativaCodigo).HasColumnType("TEXT");

        builder.HasOne<LoteImportacaoLinha>()
            .WithMany()
            .HasForeignKey(origem => origem.LoteId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_OrigensImportacao_LotesImportacao_LoteId");
    }
}
