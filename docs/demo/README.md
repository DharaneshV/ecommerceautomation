# Five-minute evaluation walkthrough

Use the [clean-checkout instructions](../../README.md#run-from-a-clean-checkout) first. Use synthetic names and addresses. Two separate browser profiles make it easy to move between roles without signing out.

### 1. Prepare the catalog as an administrator

Register a demo administrator account through the storefront using a password of 12–128 characters. Public registration gives it the Customer role. In a SQL client connected to the disposable CommerceDemo database, substitute the verified account's normalized uppercase email:

```sql
UPDATE dbo.Accounts SET Role = 'Admin' WHERE NormalizedEmail = '<UPPERCASE-DEMO-EMAIL>';
IF @@ROWCOUNT <> 1 THROW 51000, 'Expected one registered demo account', 1;
```

Sign in again to obtain an administrator token. In **Categories**, create Stationery. In **Products**, create Pocket notebook at 3.25 in Stationery. In **Inventory**, add five units and set the reorder level to two.

### 2. Place a customer order

In the second profile, register and sign in as a customer. In **Shop**, search for Pocket notebook, open its details and add it twice. Open **Cart** and verify a single line totaling 6.50. Open **Checkout**, enter a synthetic address and try Decline. The cart remains available. Select Approve to place the order and open its confirmation. **Orders** lists the customer's purchase.

![Customer confirmation with two notebooks totaling 6.50](customer-confirmation.png)

### 3. Review sales and manage the order

Return to the admin profile. **Dashboard** shows one placed order and 6.50 in sales. **Inventory** shows three notebooks available.

![Administrator dashboard with the synthetic purchase](admin-dashboard.png)

Open **Manage Orders**, select the order and choose **Cancel order**. The details now show Cancelled and Reversed. The cancellation action disappears. Refresh the customer history, inventory and dashboard: the customer sees the cancellation, available stock returns to five, sales returns to zero, and the order still counts in the status breakdown.

![Administrator order detail after a successful cancellation](admin-managed-order.png)

### 4. Explain the consistency check

Customer and administrator cancellation use the same owner lock and conditional state update. The SQL Server smoke test sends both requests concurrently; one returns 204 and the stale request returns 409. The test checks one restored unit, the reversed payment and the customer's final order status.

These committed screenshots show the running Angular storefront and API using a temporary local SQLite fixture. The separate [SQL Server browser run](https://github.com/DharaneshV/ecommerceautomation/actions/runs/49213389380) exercised both roles on empty and upgraded databases and captured corresponding screenshots in the synthetic-demo artifact.
