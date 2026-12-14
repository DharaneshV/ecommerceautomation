public sealed class Cart
{
    public int AccountId { get; set; }
}

public sealed class CartItem
{
    public int AccountId { get; set; }
    public int ProductId { get; set; }
    public int Quantity { get; set; }
    public Product Product { get; set; } = null!;
}
