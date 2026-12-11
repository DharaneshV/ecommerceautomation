using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

public sealed class Order
{
    public int Id { get; set; }
    public int AccountId { get; set; }
    public DateTime CreatedUtc { get; set; }
    [MaxLength(300)] public required string DeliveryAddress { get; set; }
    [MaxLength(20)] public string Status { get; set; } = "Placed";
    [Precision(28, 2)] public decimal Total { get; set; }
    public List<OrderItem> Items { get; } = [];
    public Payment Payment { get; set; } = new();
}

public sealed class OrderItem
{
    public int OrderId { get; set; }
    public int ProductId { get; set; }
    [MaxLength(100)] public required string Name { get; set; }
    [Precision(12, 2)] public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
}

public sealed class Payment
{
    [Key] public int OrderId { get; set; }
    [MaxLength(20)] public string Status { get; set; } = "Approved";
    [Precision(28, 2)] public decimal Amount { get; set; }
}
