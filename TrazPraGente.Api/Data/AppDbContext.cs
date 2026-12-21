using Microsoft.EntityFrameworkCore;
using TrazPraGente.Api.Entities;

namespace TrazPraGente.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Conexao> Conexoes => Set<Conexao>();
    public DbSet<Grupo> Grupos => Set<Grupo>();
    public DbSet<GrupoMembro> GrupoMembros => Set<GrupoMembro>();
    public DbSet<Pedido> Pedidos => Set<Pedido>();
    public DbSet<PedidoComprador> PedidoCompradores => Set<PedidoComprador>();
    public DbSet<PedidoItem> PedidoItens => Set<PedidoItem>();
    public DbSet<ConviteLink> ConvitesLink => Set<ConviteLink>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Usuario>(entity =>
        {
            entity.ToTable("Usuarios");
            entity.HasKey(u => u.Id);

            entity.Property(u => u.FirebaseUid)
                .IsRequired()
                .HasMaxLength(128);

            entity.Property(u => u.Nome)
                .IsRequired()
                .HasMaxLength(120);

            entity.Property(u => u.Email)
                .HasMaxLength(200);

            entity.Property(u => u.CodigoContato)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(u => u.FcmToken)
                .HasMaxLength(512);

            entity.Property(u => u.Plano)
                .IsRequired();

            entity.Property(u => u.CriadoEm)
                .IsRequired();

            entity.HasIndex(u => u.FirebaseUid).IsUnique();
            entity.HasIndex(u => u.CodigoContato).IsUnique();
        });

        modelBuilder.Entity<Conexao>(entity =>
        {
            entity.ToTable("Conexoes");
            entity.HasKey(c => c.Id);

            entity.Property(c => c.Status).IsRequired();
            entity.Property(c => c.CriadoEm).IsRequired();

            entity.HasIndex(c => new { c.UsuarioOrigemId, c.UsuarioDestinoId }).IsUnique();
            entity.HasIndex(c => c.UsuarioDestinoId);

            entity.HasOne(c => c.UsuarioOrigem)
                .WithMany(u => u.ConexoesEnviadas)
                .HasForeignKey(c => c.UsuarioOrigemId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(c => c.UsuarioDestino)
                .WithMany(u => u.ConexoesRecebidas)
                .HasForeignKey(c => c.UsuarioDestinoId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Grupo>(entity =>
        {
            entity.ToTable("Grupos");
            entity.HasKey(g => g.Id);

            entity.Property(g => g.Nome)
                .IsRequired()
                .HasMaxLength(80);

            entity.Property(g => g.CriadoEm).IsRequired();

            entity.HasIndex(g => g.CriadoPorId);

            entity.HasOne(g => g.CriadoPor)
                .WithMany(u => u.GruposCriados)
                .HasForeignKey(g => g.CriadoPorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<GrupoMembro>(entity =>
        {
            entity.ToTable("GrupoMembros");
            entity.HasKey(gm => new { gm.GrupoId, gm.UsuarioId });

            entity.Property(gm => gm.EntrouEm).IsRequired();

            entity.HasIndex(gm => gm.UsuarioId);

            entity.HasOne(gm => gm.Grupo)
                .WithMany(g => g.Membros)
                .HasForeignKey(gm => gm.GrupoId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(gm => gm.Usuario)
                .WithMany(u => u.GruposMembro)
                .HasForeignKey(gm => gm.UsuarioId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Pedido>(entity =>
        {
            entity.ToTable("Pedidos", t =>
                t.HasCheckConstraint(
                    "CK_Pedidos_DestinoExclusivo",
                    "([DestinatarioId] IS NOT NULL AND [GrupoId] IS NULL) OR ([DestinatarioId] IS NULL AND [GrupoId] IS NOT NULL)"));

            entity.HasKey(p => p.Id);

            entity.Property(p => p.Titulo)
                .HasMaxLength(80);

            entity.Property(p => p.MotivoRecusa)
                .HasMaxLength(240);

            entity.Property(p => p.Status).IsRequired();
            entity.Property(p => p.CriadoEm).IsRequired();

            entity.HasIndex(p => p.SolicitanteId);
            entity.HasIndex(p => p.DestinatarioId);
            entity.HasIndex(p => p.GrupoId);
            entity.HasIndex(p => p.Status);

            entity.HasOne(p => p.Solicitante)
                .WithMany(u => u.PedidosSolicitados)
                .HasForeignKey(p => p.SolicitanteId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.Destinatario)
                .WithMany(u => u.PedidosRecebidos)
                .HasForeignKey(p => p.DestinatarioId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.Grupo)
                .WithMany(g => g.Pedidos)
                .HasForeignKey(p => p.GrupoId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PedidoComprador>(entity =>
        {
            entity.ToTable("PedidoCompradores");
            entity.HasKey(pc => new { pc.PedidoId, pc.UsuarioId });

            entity.Property(pc => pc.IniciadoEm).IsRequired();
            entity.HasIndex(pc => pc.UsuarioId);

            entity.HasOne(pc => pc.Pedido)
                .WithMany(p => p.CompradoresAtivos)
                .HasForeignKey(pc => pc.PedidoId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(pc => pc.Usuario)
                .WithMany()
                .HasForeignKey(pc => pc.UsuarioId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PedidoItem>(entity =>
        {
            entity.ToTable("PedidoItens");
            entity.HasKey(i => i.Id);

            entity.Property(i => i.Descricao)
                .IsRequired()
                .HasMaxLength(160);

            entity.Property(i => i.Quantidade)
                .HasMaxLength(40);

            entity.Property(i => i.Observacao)
                .HasMaxLength(200);

            entity.Property(i => i.Comprado).IsRequired();
            entity.Property(i => i.EmFalta).IsRequired();

            entity.HasIndex(i => i.PedidoId);

            entity.HasOne(i => i.Pedido)
                .WithMany(p => p.Itens)
                .HasForeignKey(i => i.PedidoId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(i => i.CompradoPor)
                .WithMany()
                .HasForeignKey(i => i.CompradoPorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ConviteLink>(entity =>
        {
            entity.ToTable("ConvitesLink");
            entity.HasKey(c => c.Id);

            entity.Property(c => c.Token)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(c => c.ExpiraEm).IsRequired();
            entity.Property(c => c.MaxUsos).IsRequired();
            entity.Property(c => c.UsosAtuais).IsRequired();
            entity.Property(c => c.Revogado).IsRequired();
            entity.Property(c => c.CriadoEm).IsRequired();

            entity.HasIndex(c => c.Token).IsUnique();
            entity.HasIndex(c => c.CriadoPorId);

            entity.HasOne(c => c.CriadoPor)
                .WithMany()
                .HasForeignKey(c => c.CriadoPorId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
