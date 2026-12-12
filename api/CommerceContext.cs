using Microsoft.EntityFrameworkCore;

public sealed class CommerceContext(DbContextOptions<CommerceContext> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Inventory> Inventory => Set<Inventory>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var account = modelBuilder.Entity<Account>();
        account.Property(x => x.Email).HasMaxLength(254);
        account.Property(x => x.NormalizedEmail).HasMaxLength(254);
        account.HasIndex(x => x.NormalizedEmail).IsUnique();
        account.Property(x => x.Role).HasMaxLength(16);
        account.ToTable(t => t.HasCheckConstraint("CK_Accounts_Role", "Role IN ('Customer', 'Admin')"));

        var order = modelBuilder.Entity<Order>();
        order.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        order.HasIndex(x => new { x.AccountId, x.Id });
        order.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.OrderId);
        order.HasOne(x => x.Payment).WithOne().HasForeignKey<Payment>(x => x.OrderId);
        var orderItem = modelBuilder.Entity<OrderItem>();
        orderItem.HasKey(x => new { x.OrderId, x.ProductId });
        orderItem.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);

        var cart = modelBuilder.Entity<Cart>();
        cart.HasKey(x => x.AccountId);
        cart.Property(x => x.AccountId).ValueGeneratedNever();
        cart.HasOne<Account>().WithOne().HasForeignKey<Cart>(x => x.AccountId);
        var line = modelBuilder.Entity<CartItem>();
        line.HasKey(x => new { x.AccountId, x.ProductId });
        line.HasOne<Cart>().WithMany().HasForeignKey(x => x.AccountId);
        line.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId);
        line.ToTable(t => t.HasCheckConstraint("CK_CartItems_Quantity", "Quantity > 0"));

        var category = modelBuilder.Entity<Category>();
        category.Property(item => item.Name).HasMaxLength(100).IsRequired();
        category.HasIndex(item => item.Name).IsUnique();

        var product = modelBuilder.Entity<Product>();
        product.HasIndex(x => new { x.Price, x.Id });
        product.HasIndex(x => new { x.Name, x.Id });
        product.HasOne(x => x.Inventory).WithOne().HasForeignKey<Inventory>(x => x.ProductId);
        product.Navigation(x => x.Inventory).AutoInclude();
        var inventory = modelBuilder.Entity<Inventory>();
        inventory.HasKey(x => x.ProductId);
        inventory.ToTable(t => t.HasCheckConstraint("CK_Inventory_Quantities", "Available >= 0 AND ReorderLevel >= 0"));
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
    [System.Text.Json.Serialization.JsonIgnore]
    public Inventory Inventory { get; set; } = new();
    public int Stock => Inventory.Available;
    public decimal Price { get; set; }
    public int CategoryId { get; set; }
}

public sealed class Inventory
{
    public int ProductId { get; set; }
    public int Available { get; set; }
    public int ReorderLevel { get; set; }
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}
