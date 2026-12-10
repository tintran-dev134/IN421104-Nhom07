# Sơ đồ lớp sơ bộ — StockHub (ĐT07)

```mermaid
classDiagram
    class Warehouse {
        +Guid Id
        +string Code
        +string Name
        +string Address
    }
    class Product {
        +Guid Id
        +string Sku
        +string Name
        +string Unit
    }
    class InventoryItem {
        +Guid WarehouseId
        +Guid ProductId
        +int Quantity
        +Increase(int qty)
        +Decrease(int qty)
    }
    class StockSlip {
        +Guid Id
        +Guid WarehouseId
        +SlipType Type
        +SlipStatus Status
        +DateTime CreatedAt
        +DateTime? ApprovedAt
        +AddItem(Guid productId, int qty)
        +Approve()
        +Reject()
    }
    class StockSlipItem {
        +Guid Id
        +Guid StockSlipId
        +Guid ProductId
        +int Quantity
    }
    class ApprovalToken {
        +Guid Id
        +Guid StockSlipId
        +string TokenHash
        +DateTime ExpiresAt
        +DateTime? UsedAt
        +MarkAsUsed(DateTime utcNow)
    }

    Warehouse "1" --> "*" InventoryItem
    Product "1" --> "*" InventoryItem
    Warehouse "1" --> "*" StockSlip
    StockSlip "1" --> "*" StockSlipItem
    Product "1" --> "*" StockSlipItem
    StockSlip "1" --> "*" ApprovalToken
```
