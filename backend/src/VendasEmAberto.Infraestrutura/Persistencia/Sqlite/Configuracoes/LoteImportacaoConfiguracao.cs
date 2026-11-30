using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Entidades;

namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Configuracoes;

internal sealed class LoteImportacaoConfiguracao : IEntityTypeConfiguration<LoteImportacaoLinha>
{
    public void Configure(EntityTypeBuilder<LoteImportacaoLinha> builder)
    {
        builder.ToTable("LotesImportacao", tabela =>
        {
            tabela.HasCheckConstraint("CK_LotesImportacao_LoteId", "length(\"LoteId\") > 0");
            tabela.HasCheckConstraint(
                "CK_LotesImportacao_DigestSha256",
                "length(\"DigestSha256\") = 64 AND \"DigestSha256\" NOT GLOB '*[^0-9a-f]*'");
            tabela.HasCheckConstraint("CK_LotesImportacao_VersaoFormato", "\"VersaoFormato\" IN (1, 2)");
            tabela.HasCheckConstraint(
                "CK_LotesImportacao_MetadataVersao",
                "(\"VersaoFormato\" = 1 AND \"Finalidade\" IS NULL AND \"EscopoSelecao\" IS NULL AND \"HashFonteSha256\" IS NULL AND \"DigestManifestoSha256\" IS NULL) OR " +
                "(\"VersaoFormato\" = 2 AND \"Finalidade\" = 'Avaliacao' AND \"EscopoSelecao\" IN ('Parcial', 'Integral') AND " +
                "\"HashFonteSha256\" IS NOT NULL AND \"DigestManifestoSha256\" IS NOT NULL AND " +
                "length(\"HashFonteSha256\") = 64 AND \"HashFonteSha256\" NOT GLOB '*[^0-9a-f]*' AND " +
                "length(\"DigestManifestoSha256\") = 64 AND \"DigestManifestoSha256\" NOT GLOB '*[^0-9a-f]*')");
            tabela.HasCheckConstraint(
                "CK_LotesImportacao_IdentificadorVersaoOrigem",
                "length(\"IdentificadorVersaoOrigem\") > 0");
            tabela.HasCheckConstraint("CK_LotesImportacao_RevisaoConfirmada", "\"RevisaoConfirmada\" > 0");
        });

        builder.HasKey(lote => lote.LoteId).HasName("PK_LotesImportacao");

        builder.Property(lote => lote.LoteId)
            .HasColumnType("TEXT")
            .UseCollation("BINARY")
            .IsRequired();
        builder.Property(lote => lote.DigestSha256).HasColumnType("TEXT").IsRequired();
        builder.Property(lote => lote.VersaoFormato).HasColumnType("INTEGER");
        builder.Property(lote => lote.DataReferencia).HasColumnType("TEXT");
        builder.Property(lote => lote.IdentificadorVersaoOrigem).HasColumnType("TEXT").IsRequired();
        builder.Property(lote => lote.RevisaoConfirmada).HasColumnType("INTEGER");
        builder.Property(lote => lote.Finalidade).HasColumnType("TEXT");
        builder.Property(lote => lote.EscopoSelecao).HasColumnType("TEXT");
        builder.Property(lote => lote.HashFonteSha256).HasColumnType("TEXT");
        builder.Property(lote => lote.DigestManifestoSha256).HasColumnType("TEXT");
    }
}
