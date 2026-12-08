using Microsoft.EntityFrameworkCore;

public sealed class CommerceContext(DbContextOptions<CommerceContext> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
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
