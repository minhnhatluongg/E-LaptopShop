/* =============================================================
   E-LaptopShop — Migration 19: phân quyền theo DB + kiểm kho + blog

   Dành cho database ĐÃ CÓ dữ liệu (ví dụ Azure đã chạy run-all trước đây).
   DB mới tạo bằng 00_schema_full.sql đã có sẵn các bảng này: script chỉ bỏ qua.

   1. Vai trò mới: IT (Id 14), STOCK_AUDITOR — Kiểm kho (Id 15)
   2. Bảng RolePermissions (vai trò × quyền, chỉnh trên trang admin)
   3. Bảng StocktakeSessions + StocktakeItems (phiếu kiểm kho)
   4. Posts: thêm Category, IsFeatured
   5. Sửa dấu lịch sử kho: xuất bán (Sale) ghi số âm như code đang ghi

   Quyền mặc định của từng vai trò KHÔNG seed ở đây: API tự nạp khi khởi động
   (PermissionService.EnsureDefaultsAsync) nếu bảng RolePermissions còn trống.

   Idempotent: chạy lại an toàn.
     sqlcmd -S <server> -d <db> -U <user> -N -l 120 -f 65001 -I -b -i .\Database\19_rbac_stocktake.sql
   ============================================================= */

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

/* 1. Vai trò ---------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Code = N'IT')
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Id = 14)
    BEGIN
        SET IDENTITY_INSERT dbo.Roles ON;
        INSERT dbo.Roles (Id, Code, IsActive, Name) VALUES (14, N'IT', 1, N'IT');
        SET IDENTITY_INSERT dbo.Roles OFF;
    END
    ELSE
        INSERT dbo.Roles (Code, IsActive, Name) VALUES (N'IT', 1, N'IT');
END

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Code = N'STOCK_AUDITOR')
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Id = 15)
    BEGIN
        SET IDENTITY_INSERT dbo.Roles ON;
        INSERT dbo.Roles (Id, Code, IsActive, Name) VALUES (15, N'STOCK_AUDITOR', 1, N'Stock Auditor');
        SET IDENTITY_INSERT dbo.Roles OFF;
    END
    ELSE
        INSERT dbo.Roles (Code, IsActive, Name) VALUES (N'STOCK_AUDITOR', 1, N'Stock Auditor');
END

/* 2. RolePermissions ------------------------------------------------- */
IF OBJECT_ID(N'dbo.RolePermissions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RolePermissions (
        RoleId          int          NOT NULL,
        Permission      varchar(100) NOT NULL,
        GrantedAt       datetime2    NOT NULL CONSTRAINT DF_RolePermissions_GrantedAt DEFAULT (sysutcdatetime()),
        GrantedByUserId int          NULL,
        CONSTRAINT PK_RolePermissions PRIMARY KEY (RoleId, Permission),
        CONSTRAINT FK_RolePermissions_Roles FOREIGN KEY (RoleId) REFERENCES dbo.Roles (Id) ON DELETE CASCADE
    );
END

/* 3. Kiểm kho -------------------------------------------------------- */
IF OBJECT_ID(N'dbo.StocktakeSessions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StocktakeSessions (
        Id                int            NOT NULL IDENTITY,
        Code              varchar(30)    NOT NULL,
        Title             nvarchar(200)  NOT NULL,
        Status            varchar(20)    NOT NULL CONSTRAINT DF_StocktakeSessions_Status DEFAULT ('Counting'),
        Scope             nvarchar(300)  NULL,
        Notes             nvarchar(1000) NULL,
        ReviewNote        nvarchar(1000) NULL,
        CreatedByUserId   int            NULL,
        CreatedAt         datetime2      NOT NULL CONSTRAINT DF_StocktakeSessions_CreatedAt DEFAULT (sysutcdatetime()),
        SubmittedByUserId int            NULL,
        SubmittedAt       datetime2      NULL,
        ReviewedByUserId  int            NULL,
        ReviewedAt        datetime2      NULL,
        CONSTRAINT PK_StocktakeSessions PRIMARY KEY (Id),
        CONSTRAINT FK_StocktakeSessions_CreatedBy   FOREIGN KEY (CreatedByUserId)   REFERENCES dbo.Users (Id),
        CONSTRAINT FK_StocktakeSessions_ReviewedBy  FOREIGN KEY (ReviewedByUserId)  REFERENCES dbo.Users (Id),
        CONSTRAINT FK_StocktakeSessions_SubmittedBy FOREIGN KEY (SubmittedByUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_StocktakeSessions_CreatedByUserId   ON dbo.StocktakeSessions (CreatedByUserId);
    CREATE INDEX IX_StocktakeSessions_ReviewedByUserId  ON dbo.StocktakeSessions (ReviewedByUserId);
    CREATE INDEX IX_StocktakeSessions_SubmittedByUserId ON dbo.StocktakeSessions (SubmittedByUserId);
    CREATE INDEX IX_StocktakeSessions_Status            ON dbo.StocktakeSessions (Status, CreatedAt);
    CREATE UNIQUE INDEX UX_StocktakeSessions_Code       ON dbo.StocktakeSessions (Code);
END

IF OBJECT_ID(N'dbo.StocktakeItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StocktakeItems (
        Id               int           NOT NULL IDENTITY,
        SessionId        int           NOT NULL,
        InventoryId      int           NOT NULL,
        ProductId        int           NOT NULL,
        SystemQuantity   int           NOT NULL,
        CountedQuantity  int           NULL,
        AdjustedQuantity int           NULL,
        Note             nvarchar(500) NULL,
        CountedByUserId  int           NULL,
        CountedAt        datetime2     NULL,
        CONSTRAINT PK_StocktakeItems PRIMARY KEY (Id),
        CONSTRAINT FK_StocktakeItems_Inventories FOREIGN KEY (InventoryId) REFERENCES dbo.Inventories (Id),
        CONSTRAINT FK_StocktakeItems_Products    FOREIGN KEY (ProductId)   REFERENCES dbo.Products (Id),
        CONSTRAINT FK_StocktakeItems_Sessions    FOREIGN KEY (SessionId)   REFERENCES dbo.StocktakeSessions (Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_StocktakeItems_InventoryId ON dbo.StocktakeItems (InventoryId);
    CREATE INDEX IX_StocktakeItems_ProductId   ON dbo.StocktakeItems (ProductId);
    CREATE UNIQUE INDEX UX_StocktakeItems_Session_Inventory ON dbo.StocktakeItems (SessionId, InventoryId);
END

/* 4. Posts ----------------------------------------------------------- */
IF COL_LENGTH(N'dbo.Posts', N'Category') IS NULL
    ALTER TABLE dbo.Posts ADD Category nvarchar(50) NULL;

IF COL_LENGTH(N'dbo.Posts', N'IsFeatured') IS NULL
    ALTER TABLE dbo.Posts ADD IsFeatured bit NOT NULL CONSTRAINT DF_Posts_IsFeatured DEFAULT (CAST(0 AS bit));

/* 5. Dấu số lượng xuất bán ------------------------------------------- */
DECLARE @fixed int;
UPDATE dbo.InventoryHistories SET Quantity = -Quantity
WHERE TransactionType = N'Sale' AND Quantity > 0;
SET @fixed = @@ROWCOUNT;

COMMIT TRANSACTION;

SELECT Roles            = (SELECT COUNT(*) FROM dbo.Roles WHERE Code IN (N'IT', N'STOCK_AUDITOR')),
       RolePermissions  = (SELECT COUNT(*) FROM dbo.RolePermissions),
       StocktakeTables  = CASE WHEN OBJECT_ID(N'dbo.StocktakeItems', N'U') IS NOT NULL THEN N'OK' ELSE N'THIẾU' END,
       PostsColumns     = CASE WHEN COL_LENGTH(N'dbo.Posts', N'IsFeatured') IS NOT NULL THEN N'OK' ELSE N'THIẾU' END,
       SaleRowsFlipped  = @fixed;
