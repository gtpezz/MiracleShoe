using Microsoft.EntityFrameworkCore;
using MiracleShoe.Desktop.Models;

namespace MiracleShoe.Desktop.Data;

public partial class MiracleShoeContext : DbContext
{
    public MiracleShoeContext()
    { }

    public MiracleShoeContext(DbContextOptions<MiracleShoeContext> options)
        : base(options)
    { }

    public virtual DbSet<Category> Categories { get; set; }

    public virtual DbSet<Composition> Compositions { get; set; }

    public virtual DbSet<Item> Items { get; set; }

    public virtual DbSet<Order> Orders { get; set; }

    public virtual DbSet<OrderItem> OrderItems { get; set; }

    public virtual DbSet<Prodaction> Prodactions { get; set; }

    public virtual DbSet<Product> Products { get; set; }

    public virtual DbSet<Role> Roles { get; set; }

    public virtual DbSet<Size> Sizes { get; set; }

    public virtual DbSet<User> Users { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseSqlServer(
            System.Configuration.ConfigurationManager.ConnectionStrings["MiracleShoeDb"].ConnectionString
        );

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Categori__3214EC07AB7977B1");

            entity.Property(e => e.Name).HasMaxLength(100);

            entity.HasOne(d => d.Parent).WithMany(p => p.InverseParent)
                .HasForeignKey(d => d.ParentId)
                .HasConstraintName("FK__Categorie__Paren__3D5E1FD2");
        });

        modelBuilder.Entity<Composition>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Composit__3214EC0791622CC1");

            entity.HasIndex(e => e.Name, "UQ__Composit__737584F6621653B4").IsUnique();

            entity.Property(e => e.Name).HasMaxLength(250);
        });

        modelBuilder.Entity<Item>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Items__3214EC07A0C89AAB");

            entity.HasIndex(e => new { e.ProductId, e.SizeId }, "UQ_Product_Size").IsUnique();

            entity.HasOne(d => d.Product).WithMany(p => p.Items)
                .HasForeignKey(d => d.ProductId)
                .HasConstraintName("FK__Items__ProductId__52593CB8");

            entity.HasOne(d => d.Size).WithMany(p => p.Items)
                .HasForeignKey(d => d.SizeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Items__SizeId__534D60F1");
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Orders__3214EC0777B71A7A");

            entity.Property(e => e.Total).HasColumnType("decimal(12, 2)");

            entity.HasOne(d => d.User).WithMany(p => p.Orders)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Orders__UserId__5812160E");
        });

        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.HasKey(e => new { e.OrderId, e.ItemId }).HasName("PK__OrderIte__64B7B3F76CF0014C");

            entity.ToTable("OrderItem");

            entity.Property(e => e.UnitPrice).HasColumnType("decimal(10, 2)");

            entity.HasOne(d => d.Item).WithMany(p => p.OrderItems)
                .HasForeignKey(d => d.ItemId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OrderItem__ItemI__5DCAEF64");

            entity.HasOne(d => d.Order).WithMany(p => p.OrderItems)
                .HasForeignKey(d => d.OrderId)
                .HasConstraintName("FK__OrderItem__Order__5CD6CB2B");
        });

        modelBuilder.Entity<Prodaction>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Prodacti__3214EC074977B9F5");

            entity.HasIndex(e => e.Name, "UQ__Prodacti__737584F63494DADB").IsUnique();

            entity.Property(e => e.Name).HasMaxLength(150);
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Products__3214EC07F789EDAB");

            entity.Property(e => e.Image).HasMaxLength(255);
            entity.Property(e => e.Name).HasMaxLength(250);
            entity.Property(e => e.Price).HasColumnType("decimal(10, 2)");

            entity.HasOne(d => d.Category).WithMany(p => p.Products)
                .HasForeignKey(d => d.CategoryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Products__Catego__48CFD27E");

            entity.HasOne(d => d.Prodactions).WithMany(p => p.Products)
                .HasForeignKey(d => d.ProdactionsId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Products__Prodac__49C3F6B7");

            entity.HasMany(d => d.Compositions).WithMany(p => p.Products)
                .UsingEntity<Dictionary<string, object>>(
                    "ProductComposition",
                    r => r.HasOne<Composition>().WithMany()
                        .HasForeignKey("CompositionId")
                        .OnDelete(DeleteBehavior.ClientSetNull)
                        .HasConstraintName("FK__ProductCo__Compo__4E88ABD4"),
                    l => l.HasOne<Product>().WithMany()
                        .HasForeignKey("ProductId")
                        .HasConstraintName("FK__ProductCo__Produ__4D94879B"),
                    j =>
                    {
                        j.HasKey("ProductId", "CompositionId").HasName("PK__ProductC__5F82E5FCC0E16848");
                        j.ToTable("ProductCompositions");
                        j.IndexerProperty<int>("ProductId");
                        j.IndexerProperty<int>("CompositionId");
                    });
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Roles__3214EC07CDC01BDB");

            entity.HasIndex(e => e.Name, "UQ__Roles__737584F6A234B0D6").IsUnique();

            entity.Property(e => e.Name).HasMaxLength(50);
        });

        modelBuilder.Entity<Size>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Sizes__3214EC07A3F8AF4A");

            entity.HasIndex(e => e.Value, "UQ__Sizes__07D9BBC25CE46768").IsUnique();

            entity.Property(e => e.Value).HasMaxLength(10);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Users__3214EC07317FE8A4");

            entity.HasIndex(e => e.Login, "UQ__Users__5E55825B764FCF4A").IsUnique();

            entity.Property(e => e.FirstName).HasMaxLength(100);
            entity.Property(e => e.LastName).HasMaxLength(100);
            entity.Property(e => e.Login).HasMaxLength(100);
            entity.Property(e => e.MiddleName).HasMaxLength(100);

            entity.HasOne(d => d.Role).WithMany(p => p.Users)
                .HasForeignKey(d => d.RoleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Users__RoleId__3A81B327");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
