SET NOCOUNT ON;
-- A larger disposable fixture keeps the index review separate from the sales fixtures.
BEGIN TRANSACTION;
DECLARE @category int = (SELECT Id FROM Categories WHERE Name='Browse fixtures');
INSERT INTO Products (Name, Price, CategoryId)
SELECT CONCAT('Plan fixture ', value), value, @category FROM GENERATE_SERIES(1, 512);
INSERT INTO Inventory (ProductId, Available, ReorderLevel, UpdatedUtc)
SELECT Id, 1, 0, SYSUTCDATETIME() FROM Products WHERE Name LIKE 'Plan fixture %';
GO
SET SHOWPLAN_TEXT ON;
GO
SELECT TOP (12) Id, Name, Price FROM Products WHERE Price BETWEEN 420 AND 440 ORDER BY Price, Id;
GO
SET SHOWPLAN_TEXT OFF;
GO
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE is_disabled=1 OR is_not_trusted=1)
    THROW 51001, 'Foreign key disabled or untrusted', 1;
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE is_disabled=1 OR is_not_trusted=1)
    THROW 51002, 'Check constraint disabled or untrusted', 1;
IF EXISTS (SELECT 1 FROM Products p LEFT JOIN Inventory i ON i.ProductId=p.Id WHERE i.ProductId IS NULL)
    THROW 51003, 'Missing inventory row', 1;
IF EXISTS (SELECT 1 FROM Orders o LEFT JOIN Payments p ON p.OrderId=o.Id
    OUTER APPLY (SELECT SUM(i.Quantity*i.UnitPrice) AS Total FROM OrderItems i WHERE i.OrderId=o.Id) items
    WHERE p.OrderId IS NULL OR items.Total IS NULL OR o.Total<>items.Total OR p.Amount<>o.Total
       OR (o.Status='Cancelled' AND p.Status<>'Reversed'))
    THROW 51004, 'Inconsistent order, lines or payment', 1;
ROLLBACK TRANSACTION;
PRINT 'Constraint trust, inventory completeness and order/payment reconciliation passed.';
