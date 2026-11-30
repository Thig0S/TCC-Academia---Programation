using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Entidades;

namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Configuracoes;

internal sealed class VinculoOrigemImportacaoV2Configuracao : IEntityTypeConfiguration<VinculoOrigemImportacaoV2Linha>
{
    public void Configure(EntityTypeBuilder<VinculoOrigemImportacaoV2Linha> builder)
    {
        builder.ToTable("VinculosOrigensImportacaoV2", tabela =>
        {
            tabela.HasCheckConstraint("CK_VinculosOrigensImportacaoV2_Tipo", "\"TipoRegistro\" IN ('Venda', 'Parcela', 'Recebimento')");
            tabela.HasCheckConstraint("CK_VinculosOrigensImportacaoV2_Papel", "\"Papel\" IN ('Canonica', 'Relacionada', 'Duplicata')");
            tabela.HasCheckConstraint("CK_VinculosOrigensImportacaoV2_Coordenadas", "\"LinhaOriginal\" > 0 AND \"LinhaCanonica\" > 0");
            tabela.HasCheckConstraint("CK_VinculosOrigensImportacaoV2_Entidade", "length(\"EntidadeOrigemId\") > 0");
            tabela.HasCheckConstraint("CK_VinculosOrigensImportacaoV2_Abas", "\"AbaOriginal\" IN ('ControlePorFora', 'PrejuizosParaLancamento2026', 'PrejuizosJaLancados', 'JaEncerrados') AND \"AbaCanonica\" IN ('ControlePorFora', 'PrejuizosParaLancamento2026', 'PrejuizosJaLancados', 'JaEncerrados')");
        });

        builder.HasKey(linha => new { linha.LoteId, linha.AbaOriginal, linha.LinhaOriginal, linha.TipoRegistro, linha.EntidadeOrigemId, linha.Papel })
            .HasName("PK_VinculosOrigensImportacaoV2");
        builder.Property(linha => linha.LoteId).HasColumnType("TEXT").UseCollation("BINARY");
        builder.Property(linha => linha.AbaOriginal).HasColumnType("TEXT");
        builder.Property(linha => linha.LinhaOriginal).HasColumnType("INTEGER");
        builder.Property(linha => linha.TipoRegistro).HasColumnType("TEXT");
        builder.Property(linha => linha.EntidadeOrigemId).HasColumnType("TEXT").UseCollation("BINARY");
        builder.Property(linha => linha.Papel).HasColumnType("TEXT");
        builder.Property(linha => linha.AbaCanonica).HasColumnType("TEXT");
        builder.Property(linha => linha.LinhaCanonica).HasColumnType("INTEGER");
        builder.HasIndex(linha => new { linha.LoteId, linha.AbaCanonica, linha.LinhaCanonica })
            .HasDatabaseName("IX_VinculosOrigensImportacaoV2_Canonica");
        builder.HasOne<OrigemFisicaImportacaoV2Linha>().WithMany()
            .HasForeignKey(linha => new { linha.LoteId, linha.AbaOriginal, linha.LinhaOriginal })
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_VinculosOrigensImportacaoV2_Origem");
        builder.HasOne<OrigemFisicaImportacaoV2Linha>().WithMany()
            .HasForeignKey(linha => new { linha.LoteId, linha.AbaCanonica, linha.LinhaCanonica })
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_VinculosOrigensImportacaoV2_OrigemCanonica");
    }
}
