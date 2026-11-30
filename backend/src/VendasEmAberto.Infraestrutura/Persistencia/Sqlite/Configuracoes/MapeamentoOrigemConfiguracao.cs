using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Entidades;

namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Configuracoes;

internal sealed class MapeamentoOrigemConfiguracao : IEntityTypeConfiguration<MapeamentoOrigemLinha>
{
    public void Configure(EntityTypeBuilder<MapeamentoOrigemLinha> builder)
    {
        builder.ToTable("MapeamentosOrigem", tabela =>
        {
            tabela.HasCheckConstraint("CK_MapeamentosOrigem_LoteId", "length(\"LoteId\") > 0");
            tabela.HasCheckConstraint("CK_MapeamentosOrigem_IdOrigem", "length(\"IdOrigem\") > 0");
            tabela.HasCheckConstraint("CK_MapeamentosOrigem_IdInterno", "length(\"IdInterno\") > 0");
            tabela.HasCheckConstraint("CK_MapeamentosOrigem_TipoRegistro", "\"TipoRegistro\" IN (0, 1, 2)");
        });

        builder.HasKey(mapeamento => new { mapeamento.LoteId, mapeamento.IdOrigem })
            .HasName("PK_MapeamentosOrigem");
        builder.HasIndex(mapeamento => new { mapeamento.LoteId, mapeamento.IdInterno })
            .IsUnique()
            .HasDatabaseName("UX_MapeamentosOrigem_LoteId_IdInterno");

        builder.Property(mapeamento => mapeamento.LoteId)
            .HasColumnType("TEXT")
            .UseCollation("BINARY");
        builder.Property(mapeamento => mapeamento.IdOrigem)
            .HasColumnType("TEXT")
            .UseCollation("BINARY");
        builder.Property(mapeamento => mapeamento.TipoRegistro)
            .HasConversion<int>()
            .HasColumnType("INTEGER");
        builder.Property(mapeamento => mapeamento.IdInterno)
            .HasColumnType("TEXT")
            .UseCollation("BINARY");

        builder.HasOne<LoteImportacaoLinha>()
            .WithMany()
            .HasForeignKey(mapeamento => mapeamento.LoteId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_MapeamentosOrigem_LotesImportacao_LoteId");
        builder.HasOne<IdentificadorLinha>()
            .WithMany()
            .HasForeignKey(mapeamento => new { mapeamento.IdInterno, mapeamento.TipoRegistro })
            .HasPrincipalKey(identificador => new { identificador.Id, identificador.Tipo })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_MapeamentosOrigem_Identificadores_IdInterno_TipoRegistro");
    }
}
