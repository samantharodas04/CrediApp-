using Microsoft.EntityFrameworkCore;
using CreditosApi.Models;

namespace CreditosApi.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options)
            : base(options) { }

        public DbSet<CodigoVerificacion> CodigosVerificacion { get; set; }
        public DbSet<Usuario> Usuarios { get; set; }
        public DbSet<Cliente> Clientes { get; set; }
        public DbSet<Item> Items { get; set; }
        public DbSet<Deuda> Deudas { get; set; }
        public DbSet<DeudaDetalle> DeudaDetalles { get; set; }
        public DbSet<Pago> Pagos { get; set; }
        public DbSet<Venta> Ventas { get; set; }
        public DbSet<VentaDetalle> VentaDetalles { get; set; }
        public DbSet<UsuarioNotificacion> UsuarioNotificaciones { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // ==========================================
            // CÓDIGOS DE VERIFICACIÓN
            // ==========================================

            modelBuilder.Entity<CodigoVerificacion>(entity =>
            {
                entity.ToTable("CodigosVerificacion");

                entity.HasKey(c => c.Id);

                entity.Property(c => c.CodigoHash)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.Property(c => c.TokenActivacionHash)
                    .HasMaxLength(200);

                entity.Property(c => c.Tipo)
                    .HasMaxLength(30)
                    .IsRequired()
                    .HasDefaultValue("Verificacion");

                entity.Property(c => c.TokenRecuperacionHash)
                    .HasMaxLength(200);

                entity.HasOne(c => c.Cliente)
                    .WithMany()
                    .HasForeignKey(c => c.ClienteId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(c => c.Usuario)
                .WithMany()
                .HasForeignKey(c => c.UsuarioId)
                .OnDelete(DeleteBehavior.NoAction);

                entity.HasIndex(c => c.ClienteId);
                entity.HasIndex(c => c.UsuarioId);
                entity.HasIndex(c => new { c.ClienteId, c.Tipo, c.FechaCreacion });
                entity.HasIndex(c => new { c.UsuarioId, c.Tipo, c.FechaCreacion });
            });

            // ==========================================
            // VENTAS
            // ==========================================

            modelBuilder.Entity<Venta>()
                .Property(v => v.Total)
                .HasPrecision(18, 2);

            modelBuilder.Entity<VentaDetalle>()
                .Property(v => v.PrecioUnitario)
                .HasPrecision(18, 2);

            modelBuilder.Entity<UsuarioNotificacion>(e =>
            {
                e.Property(p => p.FechaRegistro)
                    .HasColumnType("datetime2")
                    .HasDefaultValueSql("SYSUTCDATETIME()");
            });

            modelBuilder.Entity<Venta>()
                .HasOne(v => v.Usuario)
                .WithMany()
                .HasForeignKey(v => v.UsuarioId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Venta>()
                .HasOne(v => v.Cliente)
                .WithMany()
                .HasForeignKey(v => v.ClienteId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<VentaDetalle>()
                .HasOne(d => d.Venta)
                .WithMany(v => v.Detalles)
                .HasForeignKey(d => d.VentaId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<VentaDetalle>()
                .HasOne(d => d.Item)
                .WithMany()
                .HasForeignKey(d => d.ItemId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Venta>()
                .HasIndex(v => new { v.UsuarioId, v.Fecha });

            // ==========================================
            // PAGOS
            // ==========================================

            modelBuilder.Entity<Pago>(b =>
            {
                b.ToTable("Pagos");

                b.Property(p => p.Monto)
                    .HasColumnType("decimal(10,2)");

                b.HasOne(p => p.Deuda)
                    .WithMany(d => d.Pagos)
                    .HasForeignKey(p => p.DeudaId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // ==========================================
            // ITEMS
            // ==========================================

            modelBuilder.Entity<Item>()
                .Property(i => i.Stock)
                .HasDefaultValue(0);

            modelBuilder.Entity<Item>()
                .HasQueryFilter(i => i.IsActivo);

            modelBuilder.Entity<Item>()
                .Property(i => i.Nombre)
                .HasMaxLength(200)
                .IsRequired();

            modelBuilder.Entity<Item>()
                .Property(i => i.Descripcion)
                .HasMaxLength(500);

            modelBuilder.Entity<Item>()
                .Property(i => i.Foto)
                .HasColumnType("nvarchar(max)");

            modelBuilder.Entity<Item>()
                .Property(i => i.Precio)
                .HasColumnType("decimal(10,2)")
                .IsRequired();

            modelBuilder.Entity<Item>()
                .Property(i => i.FechaRegistro)
                .HasDefaultValueSql("GETDATE()");

            // ==========================================
            // DEUDA DETALLE
            // ==========================================

            modelBuilder.Entity<DeudaDetalle>()
                .ToTable("DeudaDetalle");

            modelBuilder.Entity<DeudaDetalle>()
                .HasOne(dd => dd.Deuda)
                .WithMany(d => d.Detalles)
                .HasForeignKey(dd => dd.DeudaId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<DeudaDetalle>()
                .HasOne(dd => dd.Item)
                .WithMany()
                .HasForeignKey(dd => dd.ItemId)
                .OnDelete(DeleteBehavior.SetNull);

            // ==========================================
            // USUARIO
            // ==========================================

            modelBuilder.Entity<Usuario>()
                .Property(u => u.NombreTienda)
                .HasMaxLength(150)
                .IsRequired();

            modelBuilder.Entity<Usuario>()
                .Property(u => u.Dpi)
                .HasColumnName("dpi");

            // Las cuentas existentes se consideran verificadas.
            // Los nuevos registros establecerán false expresamente.
            modelBuilder.Entity<Usuario>()
                .Property(u => u.EmailVerificado)
                .HasDefaultValue(true);

            modelBuilder.Entity<Usuario>()
                .HasIndex(u => u.Email)
                .IsUnique();

            modelBuilder.Entity<Usuario>()
                .HasIndex(u => u.Dpi)
                .IsUnique();

            // ==========================================
            // CLIENTE
            // ==========================================

            modelBuilder.Entity<Cliente>()
                .HasIndex(c => new { c.UsuarioId, c.Dpi })
                .IsUnique();

            modelBuilder.Entity<Cliente>()
                .HasOne(c => c.Usuario)
                .WithMany(u => u.Clientes)
                .HasForeignKey(c => c.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Cliente>()
                .Property(c => c.Nombre)
                .HasMaxLength(200)
                .IsRequired();

            modelBuilder.Entity<Cliente>()
                .Property(c => c.Email)
                .HasMaxLength(200);

            modelBuilder.Entity<Cliente>()
                .Property(c => c.Telefono)
                .HasMaxLength(20);

            modelBuilder.Entity<Cliente>()
                .Property(c => c.FechaRegistro)
                .HasDefaultValueSql("GETDATE()");

            // ==========================================
            // DEUDAS
            // ==========================================

            modelBuilder.Entity<Deuda>()
                .Property(d => d.Monto)
                .HasPrecision(10, 2);

            // Se conserva la configuración de relación existente.
            modelBuilder.Entity<Deuda>()
                .HasOne(d => d.Usuario)
                .WithMany()
                .HasForeignKey(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Deuda>()
                .HasOne(d => d.Cliente)
                .WithMany()
                .HasForeignKey(d => d.ClienteId)
                .OnDelete(DeleteBehavior.Restrict);

            // ==========================================
            // RELACIÓN USUARIO - ITEMS
            // ==========================================

            modelBuilder.Entity<Item>()
                .HasOne(i => i.Usuario)
                .WithMany(u => u.Items)
                .HasForeignKey(i => i.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}

