using Microsoft.EntityFrameworkCore;

public sealed class CommerceContext(DbContextOptions<CommerceContext> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Product> Products => Set<Product>();
    public DbSet<Account> Accounts => Set<Account>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var account = modelBuilder.Entity<Account>();
        account.Property(x => x.Email).HasMaxLength(254);
        account.Property(x => x.NormalizedEmail).HasMaxLength(254);
        account.HasIndex(x => x.NormalizedEmail).IsUnique();
        account.Property(x => x.Role).HasMaxLength(16);
        account.ToTable(t => t.HasCheckConstraint("CK_Accounts_Role", "Role IN ('Customer', 'Admin')"));

        var category = modelBuilder.Entity<Category>();
        category.Property(item => item.Name).HasMaxLength(100).IsRequired();
        category.HasIndex(item => item.Name).IsUnique();

        var product = modelBuilder.Entity<Product>();
        product.Property(item => item.Name).HasMaxLength(100).IsRequired();
        product.Property(item => item.Price).HasPrecision(12, 2);
        product.HasIndex(item => new { item.CategoryId, item.Name }).IsUnique();
        product.HasOne<Category>().WithMany().HasForeignKey(item => item.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
        product.ToTable(table => table.HasCheckConstraint("CK_Products_Price", "Price > 0"));
    }
}

public sealed class Category
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

public sealed class Product
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public decimal Price { get; set; }
    public int CategoryId { get; set; }
}
