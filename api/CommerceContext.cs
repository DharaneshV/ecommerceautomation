using Microsoft.EntityFrameworkCore;

public sealed class CommerceContext(DbContextOptions<CommerceContext> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var category = modelBuilder.Entity<Category>();
        category.Property(item => item.Name).HasMaxLength(100).IsRequired();
        category.HasIndex(item => item.Name).IsUnique();
    }
}

public sealed class Category
{
    public int Id { get; set; }
    public required string Name { get; set; }
}
