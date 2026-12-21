:on error exit
/* =====================================================================
   21_catalog_multigroup.sql — nâng cấp DB đang chạy lên cửa hàng đa ngành hàng
   (laptop, PC gaming, ghế gaming, chuột, bàn phím). Hợp đồng: docs/09_MULTI_GROUP_CATALOG_DESIGN.md
   ---------------------------------------------------------------------
   Dành cho DB ĐÃ CÓ dữ liệu (ví dụ Azure). Cũng chạy được trên DB mới tạo bằng
   00_schema_full.sql: khi đó phần schema tự bỏ qua, chỉ bổ sung dữ liệu cấu hình.

   Làm gì (tất cả trong MỘT transaction):
     1. Schema cộng thêm, đúng tên/kiểu/ràng buộc như 00_schema_full.sql:
        bảng ProductGroups, CategoryAttributes, ProductSpecValues; cột mới ở Categories,
        Products, ProductAttributes, ProductAttributeValues, ProductVariants, Inventories,
        ShoppingCartItems, OrderItems, Orders; FK, CHECK, index lọc (filtered).
     2. Dữ liệu cấu hình (mục 3 tài liệu thiết kế): 5 nhóm (Id 1–5), danh mục hiện có
        GroupId = laptop, 4 danh mục gốc cho nhóm mới, thuộc tính + giá trị (có slug),
        bộ thuộc tính theo nhóm (CategoryAttributes), slug cho giá trị cũ dạng ASCII.
     3. Sửa dữ liệu: mỗi biến thể có một dòng Inventories (VariantId) = MAX(StockQuantity, 0);
        lịch sử 'Sale' ghi số dương → số âm; OrderItems.ProductName lấy từ Products.Name.
   KHÔNG đổi Id/slug/giá/tên sản phẩm laptop, KHÔNG xoá/gộp dữ liệu người dùng.

   Kiểm tra trước (có lỗi → apply từ chối, dry-run liệt kê rồi dừng với exit code 1):
     Inventories trùng dòng cấp sản phẩm, CurrentStock âm, giỏ hàng trùng (ShoppingCartId, ProductId),
     Barcode biến thể trùng, biến thể Price < 0 hoặc CompareAtPrice < Price, slug giá trị thuộc tính
     sẽ bị trùng, cột đã có nhưng sai kiểu.

   CÁCH CHẠY (bắt buộc -v Mode; luôn dùng -f 65001 vì có tiếng Việt, -I vì index lọc):
     1) Xem trước — chạy hết trong transaction rồi ROLLBACK, in kế hoạch + số liệu trước/sau:
        sqlcmd -S <server> -d <db> -U <user> -N -l 120 -f 65001 -I -b -v Mode=dryrun -i .\Database\21_catalog_multigroup.sql
     2) Đọc kết quả (Products/Laptops/fingerprint TRƯỚC = SAU), rồi áp dụng (COMMIT):
        sqlcmd -S <server> -d <db> -U <user> -N -l 120 -f 65001 -I -b -v Mode=apply  -i .\Database\21_catalog_multigroup.sql
     LocalDB (Windows auth): sqlcmd -S "(localdb)\MSSQLLocalDB" -d <db> -E -f 65001 -I -b -v Mode=dryrun -i ...
     Mật khẩu: sqlcmd hỏi khi chạy, hoặc đặt biến môi trường SQLCMDPASSWORD (không ghi -P trên dòng lệnh).
   Exit code: 0 = thành công (dry-run: sẵn sàng apply); 1 = lỗi/bị chặn — DB không đổi.

   Không truyền -v Mode (đã thử với sqlcmd 15): sqlcmd in "'Mode' scripting variable not defined."
   và thoát exit 1 TRƯỚC khi gửi lệnh nào (nhờ dòng ":on error exit" ở đầu, kể cả khi quên -b).
   Mở trong SSMS không bật SQLCMD Mode: batch đầu lỗi cú pháp ở ":on error exit", các batch sau
   thấy không có transaction nên SET NOEXEC ON → không thay đổi gì. Giá trị Mode khác dryrun/apply
   (kể cả chuỗi "$(Mode)" nguyên văn) → THROW trước mọi thay đổi.
   Lưu ý: sqlcmd đọc cả biến môi trường tên Mode nếu có — đừng đặt biến môi trường Mode.

   Thứ tự triển khai cho DB đang chạy: backup (Azure: point-in-time restore có sẵn, hoặc xuất .bacpac)
   → 21 dryrun → xem → 21 apply → (Development) 22_seed_gear_demo.sql → rồi mới deploy API mới
   (API mới đọc các cột mới). API cũ vẫn chạy được trên schema mới (chỉ cộng thêm).
   Dry-run cũng giữ khoá schema trên các bảng trong vài giây: chạy lúc ít truy cập.
   Gỡ: 21_catalog_multigroup_rollback.sql (xem hướng dẫn trong file đó). Rollback dựa vào dấu ELS21_* (extended
   property trên dbo.ProductGroups, chỉ ghi khi chính script này tạo bảng ProductGroups): Max*IdBefore,
   DdlPresentBefore và danh sách Id lịch sử 'Sale' đã đổi dấu (ELS21_SaleFlipped_*, ELS21_SaleFlippedCount).
   Chạy lại an toàn (idempotent).
   ===================================================================== */
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;

EXEC sp_set_session_context N'mg21.step', 0;

DECLARE @Mode nvarchar(50) = LOWER(LTRIM(RTRIM(N'$(Mode)')));
IF @Mode NOT IN (N'dryrun', N'apply')
    THROW 52100, N'21: thiếu hoặc sai -v Mode. Dùng -v Mode=dryrun (xem trước) hoặc -v Mode=apply (áp dụng). Chưa thay đổi gì.', 1;
IF @@TRANCOUNT > 0
    THROW 52101, N'21: phiên đang có transaction mở. Chạy script trong một phiên mới.', 1;

PRINT N'======================================================================';
PRINT N' 21_catalog_multigroup — chế độ: ' + UPPER(@Mode) + CASE WHEN @Mode = N'dryrun' THEN N' (chạy thử, ROLLBACK cuối)' ELSE N' (COMMIT cuối)' END;
PRINT N' Server  : ' + ISNULL(CAST(@@SERVERNAME AS nvarchar(128)), N'?');
DECLARE @compat nvarchar(10) = CAST((SELECT compatibility_level FROM sys.databases WHERE database_id = DB_ID()) AS nvarchar(10));
PRINT N' Database: ' + DB_NAME() + N'   (compatibility level ' + @compat + N')';
PRINT N' Lúc (UTC): ' + CONVERT(nvarchar(30), SYSUTCDATETIME(), 120);
PRINT N'======================================================================';

IF OBJECT_ID(N'dbo.Products', N'U') IS NULL OR OBJECT_ID(N'dbo.Categories', N'U') IS NULL
    THROW 52102, N'21: database này không có dbo.Products / dbo.Categories — sai đích (-d)? Dừng, chưa thay đổi gì.', 1;

DECLARE @missingTables nvarchar(max) = (
    SELECT STRING_AGG(t.n, N', ') FROM (VALUES (N'Inventories'), (N'InventoryHistories'), (N'ProductVariants'),
        (N'ProductAttributes'), (N'ProductAttributeValues'), (N'ProductImages'), (N'ShoppingCartItems'),
        (N'OrderItems'), (N'Orders')) t(n)
    WHERE OBJECT_ID(N'dbo.' + t.n, N'U') IS NULL);
IF @missingTables IS NOT NULL
BEGIN
    DECLARE @mt nvarchar(2000) = N'21: thiếu bảng ' + @missingTables + N' — DB chưa đủ schema của E-LaptopShop. Dừng.';
    THROW 52103, @mt, 1;
END

/* ---------------------------------------------------------------------
   Bảng tạm (tạo NGOÀI transaction nên còn sau ROLLBACK của dry-run)
   --------------------------------------------------------------------- */
IF OBJECT_ID(N'tempdb..#mg21_ctx') IS NOT NULL DROP TABLE #mg21_ctx;
IF OBJECT_ID(N'tempdb..#mg21_snap') IS NOT NULL DROP TABLE #mg21_snap;
IF OBJECT_ID(N'tempdb..#mg21_issue') IS NOT NULL DROP TABLE #mg21_issue;
IF OBJECT_ID(N'tempdb..#mg21_ddl') IS NOT NULL DROP TABLE #mg21_ddl;
IF OBJECT_ID(N'tempdb..#mg21_log') IS NOT NULL DROP TABLE #mg21_log;
IF OBJECT_ID(N'tempdb..#mg21_groups') IS NOT NULL DROP TABLE #mg21_groups;
IF OBJECT_ID(N'tempdb..#mg21_roots') IS NOT NULL DROP TABLE #mg21_roots;
IF OBJECT_ID(N'tempdb..#mg21_attrs') IS NOT NULL DROP TABLE #mg21_attrs;
IF OBJECT_ID(N'tempdb..#mg21_vals') IS NOT NULL DROP TABLE #mg21_vals;
IF OBJECT_ID(N'tempdb..#mg21_binds') IS NOT NULL DROP TABLE #mg21_binds;

CREATE TABLE #mg21_ctx (
    Mode nvarchar(10) COLLATE DATABASE_DEFAULT NOT NULL,
    MaxVariantIdBefore int NOT NULL, MaxInventoryIdBefore int NOT NULL, MaxCategoryIdBefore int NOT NULL,
    MaxAttributeIdBefore int NOT NULL, MaxAttributeValueIdBefore int NOT NULL, MaxInventoryHistoryIdBefore int NOT NULL,
    HadProductGroups bit NOT NULL, PresentBefore int NULL);

CREATE TABLE #mg21_snap (
    Phase nvarchar(20) COLLATE DATABASE_DEFAULT NOT NULL,
    Products int, Laptops int, Categories int, LaptopCategories int, Inventories int, VariantInventories int,
    Variants int, Orders int, OrderItems int, Groups int, Attributes int, AttributeValues int, GroupAttributes int,
    FpLaptops int, ShaLaptops varchar(20), FpAllProducts int, FpLaptopCategories int, ShaLaptopCategories varchar(20));

CREATE TABLE #mg21_issue (
    Seq int IDENTITY PRIMARY KEY, Code varchar(30) COLLATE DATABASE_DEFAULT NOT NULL, Blocking bit NOT NULL,
    Detail nvarchar(600) COLLATE DATABASE_DEFAULT NOT NULL);

CREATE TABLE #mg21_log (
    Seq int IDENTITY PRIMARY KEY, Step nvarchar(60) COLLATE DATABASE_DEFAULT NOT NULL, Rows int NOT NULL,
    Note nvarchar(400) COLLATE DATABASE_DEFAULT NULL);

-- Đối tượng schema cần có (theo 00_schema_full.sql). Ddl NULL = tạo kèm bảng, chỉ kiểm tra.
CREATE TABLE #mg21_ddl (
    Seq int PRIMARY KEY, Kind varchar(10) COLLATE DATABASE_DEFAULT NOT NULL,
    Tbl sysname COLLATE DATABASE_DEFAULT NOT NULL, Name sysname COLLATE DATABASE_DEFAULT NOT NULL,
    Spec varchar(60) COLLATE DATABASE_DEFAULT NULL, Ddl nvarchar(max) COLLATE DATABASE_DEFAULT NULL,
    Present bit NULL, Actual varchar(60) COLLATE DATABASE_DEFAULT NULL);

INSERT #mg21_ddl (Seq, Kind, Tbl, Name, Spec, Ddl) VALUES
 (10, 'TABLE', 'ProductGroups', 'ProductGroups', NULL, N'CREATE TABLE [dbo].[ProductGroups] (
    [Id] int NOT NULL IDENTITY,
    [Code] varchar(50) NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [Description] nvarchar(500) NULL,
    [Icon] varchar(50) NULL,
    [DisplayOrder] int NOT NULL DEFAULT 0,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [CreatedAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_ProductGroups] PRIMARY KEY ([Id])
);'),
 (11, 'PK',     'ProductGroups', 'PK_ProductGroups', NULL, NULL),
 (12, 'INDEX',  'ProductGroups', 'UX_ProductGroups_Code', NULL, N'CREATE UNIQUE INDEX [UX_ProductGroups_Code] ON [dbo].[ProductGroups] ([Code]);'),

 (20, 'COLUMN', 'Categories', 'GroupId', 'int NULL', N'ALTER TABLE [dbo].[Categories] ADD [GroupId] int NULL;'),
 (21, 'COLUMN', 'Products', 'IsFeatured', 'bit NOT NULL', N'ALTER TABLE [dbo].[Products] ADD [IsFeatured] bit NOT NULL DEFAULT CAST(0 AS bit);'),
 (22, 'COLUMN', 'ProductAttributes', 'DataType', 'varchar(20) NOT NULL', N'ALTER TABLE [dbo].[ProductAttributes] ADD [DataType] varchar(20) NOT NULL DEFAULT ''Option'';'),
 (23, 'COLUMN', 'ProductAttributes', 'Unit', 'nvarchar(20) NULL', N'ALTER TABLE [dbo].[ProductAttributes] ADD [Unit] nvarchar(20) NULL;'),
 (24, 'COLUMN', 'ProductAttributes', 'Description', 'nvarchar(300) NULL', N'ALTER TABLE [dbo].[ProductAttributes] ADD [Description] nvarchar(300) NULL;'),
 (25, 'COLUMN', 'ProductAttributes', 'MinValue', 'decimal(18,4) NULL', N'ALTER TABLE [dbo].[ProductAttributes] ADD [MinValue] decimal(18,4) NULL;'),
 (26, 'COLUMN', 'ProductAttributes', 'MaxValue', 'decimal(18,4) NULL', N'ALTER TABLE [dbo].[ProductAttributes] ADD [MaxValue] decimal(18,4) NULL;'),
 (27, 'COLUMN', 'ProductAttributeValues', 'Slug', 'varchar(120) NULL', N'ALTER TABLE [dbo].[ProductAttributeValues] ADD [Slug] varchar(120) NULL;'),
 (28, 'COLUMN', 'ProductVariants', 'Name', 'nvarchar(200) NULL', N'ALTER TABLE [dbo].[ProductVariants] ADD [Name] nvarchar(200) NULL;'),
 (29, 'COLUMN', 'ProductVariants', 'ImageId', 'int NULL', N'ALTER TABLE [dbo].[ProductVariants] ADD [ImageId] int NULL;'),
 (30, 'COLUMN', 'ProductVariants', 'IsDefault', 'bit NOT NULL', N'ALTER TABLE [dbo].[ProductVariants] ADD [IsDefault] bit NOT NULL DEFAULT CAST(0 AS bit);'),
 (31, 'COLUMN', 'ProductVariants', 'DisplayOrder', 'int NOT NULL', N'ALTER TABLE [dbo].[ProductVariants] ADD [DisplayOrder] int NOT NULL DEFAULT 0;'),
 (32, 'COLUMN', 'ProductVariants', 'UpdatedAt', 'datetime2 NULL', N'ALTER TABLE [dbo].[ProductVariants] ADD [UpdatedAt] datetime2 NULL;'),
 (33, 'COLUMN', 'Inventories', 'VariantId', 'int NULL', N'ALTER TABLE [dbo].[Inventories] ADD [VariantId] int NULL;'),
 (34, 'COLUMN', 'ShoppingCartItems', 'VariantId', 'int NULL', N'ALTER TABLE [dbo].[ShoppingCartItems] ADD [VariantId] int NULL;'),
 (35, 'COLUMN', 'OrderItems', 'VariantId', 'int NULL', N'ALTER TABLE [dbo].[OrderItems] ADD [VariantId] int NULL;'),
 (36, 'COLUMN', 'OrderItems', 'ProductName', 'nvarchar(200) NULL', N'ALTER TABLE [dbo].[OrderItems] ADD [ProductName] nvarchar(200) NULL;'),
 (37, 'COLUMN', 'OrderItems', 'VariantName', 'nvarchar(200) NULL', N'ALTER TABLE [dbo].[OrderItems] ADD [VariantName] nvarchar(200) NULL;'),
 (38, 'COLUMN', 'OrderItems', 'ListPrice', 'decimal(18,2) NULL', N'ALTER TABLE [dbo].[OrderItems] ADD [ListPrice] decimal(18,2) NULL;'),
 (39, 'COLUMN', 'Orders', 'IdempotencyKey', 'varchar(64) NULL', N'ALTER TABLE [dbo].[Orders] ADD [IdempotencyKey] varchar(64) NULL;'),

 (50, 'CHECK',  'ProductAttributes', 'CK_ProductAttributes_DataType', NULL, N'ALTER TABLE [dbo].[ProductAttributes] ADD CONSTRAINT [CK_ProductAttributes_DataType] CHECK ([DataType] IN (''Text'',''Number'',''Boolean'',''Option'',''MultiOption''));'),
 (51, 'CHECK',  'ProductVariants', 'CK_ProductVariants_CompareAtPrice', NULL, N'ALTER TABLE [dbo].[ProductVariants] ADD CONSTRAINT [CK_ProductVariants_CompareAtPrice] CHECK ([CompareAtPrice] IS NULL OR [CompareAtPrice] >= [Price]);'),
 (52, 'CHECK',  'ProductVariants', 'CK_ProductVariants_Price', NULL, N'ALTER TABLE [dbo].[ProductVariants] ADD CONSTRAINT [CK_ProductVariants_Price] CHECK ([Price] >= 0);'),
 (53, 'CHECK',  'Inventories', 'CK_Inventories_CurrentStock_NonNegative', NULL, N'ALTER TABLE [dbo].[Inventories] ADD CONSTRAINT [CK_Inventories_CurrentStock_NonNegative] CHECK ([CurrentStock] >= 0);'),

 (60, 'FK', 'Categories', 'FK_Categories_ProductGroups', NULL, N'ALTER TABLE [dbo].[Categories] ADD CONSTRAINT [FK_Categories_ProductGroups] FOREIGN KEY ([GroupId]) REFERENCES [dbo].[ProductGroups] ([Id]) ON DELETE NO ACTION;'),
 (61, 'FK', 'ProductVariants', 'FK_ProductVariants_ProductImages', NULL, N'ALTER TABLE [dbo].[ProductVariants] ADD CONSTRAINT [FK_ProductVariants_ProductImages] FOREIGN KEY ([ImageId]) REFERENCES [dbo].[ProductImages] ([Id]);'),
 (62, 'FK', 'Inventories', 'FK_Inventories_ProductVariants', NULL, N'ALTER TABLE [dbo].[Inventories] ADD CONSTRAINT [FK_Inventories_ProductVariants] FOREIGN KEY ([VariantId]) REFERENCES [dbo].[ProductVariants] ([Id]) ON DELETE NO ACTION;'),
 (63, 'FK', 'ShoppingCartItems', 'FK_ShoppingCartItems_ProductVariants', NULL, N'ALTER TABLE [dbo].[ShoppingCartItems] ADD CONSTRAINT [FK_ShoppingCartItems_ProductVariants] FOREIGN KEY ([VariantId]) REFERENCES [dbo].[ProductVariants] ([Id]) ON DELETE NO ACTION;'),
 (64, 'FK', 'OrderItems', 'FK_OrderItems_ProductVariants', NULL, N'ALTER TABLE [dbo].[OrderItems] ADD CONSTRAINT [FK_OrderItems_ProductVariants] FOREIGN KEY ([VariantId]) REFERENCES [dbo].[ProductVariants] ([Id]) ON DELETE NO ACTION;'),

 (70, 'TABLE', 'CategoryAttributes', 'CategoryAttributes', NULL, N'CREATE TABLE [dbo].[CategoryAttributes] (
    [Id] int NOT NULL IDENTITY,
    [GroupId] int NOT NULL,
    [CategoryId] int NULL,
    [AttributeId] int NOT NULL,
    [Section] nvarchar(100) NULL,
    [DisplayOrder] int NOT NULL DEFAULT 0,
    [IsRequired] bit NOT NULL DEFAULT CAST(0 AS bit),
    [IsFilterable] bit NOT NULL DEFAULT CAST(0 AS bit),
    [IsComparable] bit NOT NULL DEFAULT CAST(1 AS bit),
    [ShowOnCard] bit NOT NULL DEFAULT CAST(0 AS bit),
    [IsVariantOption] bit NOT NULL DEFAULT CAST(0 AS bit),
    [DisplayTemplate] nvarchar(100) NULL,
    CONSTRAINT [PK_CategoryAttributes] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_CategoryAttributes_Categories] FOREIGN KEY ([CategoryId]) REFERENCES [dbo].[Categories] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_CategoryAttributes_ProductAttributes] FOREIGN KEY ([AttributeId]) REFERENCES [dbo].[ProductAttributes] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_CategoryAttributes_ProductGroups] FOREIGN KEY ([GroupId]) REFERENCES [dbo].[ProductGroups] ([Id]) ON DELETE CASCADE
);'),
 (71, 'PK', 'CategoryAttributes', 'PK_CategoryAttributes', NULL, NULL),
 (72, 'FK', 'CategoryAttributes', 'FK_CategoryAttributes_Categories', NULL, NULL),
 (73, 'FK', 'CategoryAttributes', 'FK_CategoryAttributes_ProductAttributes', NULL, NULL),
 (74, 'FK', 'CategoryAttributes', 'FK_CategoryAttributes_ProductGroups', NULL, NULL),

 (80, 'TABLE', 'ProductSpecValues', 'ProductSpecValues', NULL, N'CREATE TABLE [dbo].[ProductSpecValues] (
    [Id] int NOT NULL IDENTITY,
    [ProductId] int NOT NULL,
    [AttributeId] int NOT NULL,
    [AttributeValueId] int NULL,
    [TextValue] nvarchar(500) NULL,
    [NumberValue] decimal(18,4) NULL,
    [BoolValue] bit NULL,
    [DisplayOrder] int NOT NULL DEFAULT 0,
    CONSTRAINT [PK_ProductSpecValues] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_ProductSpecValues_HasValue] CHECK ([AttributeValueId] IS NOT NULL OR [TextValue] IS NOT NULL OR [NumberValue] IS NOT NULL OR [BoolValue] IS NOT NULL),
    CONSTRAINT [FK_ProductSpecValues_ProductAttributeValues] FOREIGN KEY ([AttributeValueId]) REFERENCES [dbo].[ProductAttributeValues] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ProductSpecValues_ProductAttributes] FOREIGN KEY ([AttributeId]) REFERENCES [dbo].[ProductAttributes] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ProductSpecValues_Products] FOREIGN KEY ([ProductId]) REFERENCES [dbo].[Products] ([Id]) ON DELETE CASCADE
);'),
 (81, 'PK',    'ProductSpecValues', 'PK_ProductSpecValues', NULL, NULL),
 (82, 'CHECK', 'ProductSpecValues', 'CK_ProductSpecValues_HasValue', NULL, NULL),
 (83, 'FK',    'ProductSpecValues', 'FK_ProductSpecValues_ProductAttributeValues', NULL, NULL),
 (84, 'FK',    'ProductSpecValues', 'FK_ProductSpecValues_ProductAttributes', NULL, NULL),
 (85, 'FK',    'ProductSpecValues', 'FK_ProductSpecValues_Products', NULL, NULL),

 (100, 'INDEX', 'Categories', 'IX_Categories_GroupId', NULL, N'CREATE INDEX [IX_Categories_GroupId] ON [dbo].[Categories] ([GroupId]);'),
 (101, 'INDEX', 'CategoryAttributes', 'IX_CategoryAttributes_AttributeId', NULL, N'CREATE INDEX [IX_CategoryAttributes_AttributeId] ON [dbo].[CategoryAttributes] ([AttributeId]);'),
 (102, 'INDEX', 'CategoryAttributes', 'IX_CategoryAttributes_CategoryId', NULL, N'CREATE INDEX [IX_CategoryAttributes_CategoryId] ON [dbo].[CategoryAttributes] ([CategoryId]);'),
 (103, 'INDEX', 'CategoryAttributes', 'UX_CategoryAttributes_Group_Category_Attribute', NULL, N'CREATE UNIQUE INDEX [UX_CategoryAttributes_Group_Category_Attribute] ON [dbo].[CategoryAttributes] ([GroupId], [CategoryId], [AttributeId]);'),
 (104, 'INDEX', 'Inventories', 'UX_Inventories_Product_NoVariant', NULL, N'CREATE UNIQUE INDEX [UX_Inventories_Product_NoVariant] ON [dbo].[Inventories] ([ProductId]) WHERE [VariantId] IS NULL;'),
 (105, 'INDEX', 'Inventories', 'UX_Inventories_Variant', NULL, N'CREATE UNIQUE INDEX [UX_Inventories_Variant] ON [dbo].[Inventories] ([VariantId]) WHERE [VariantId] IS NOT NULL;'),
 (106, 'INDEX', 'OrderItems', 'IX_OrderItems_VariantId', NULL, N'CREATE INDEX [IX_OrderItems_VariantId] ON [dbo].[OrderItems] ([VariantId]);'),
 (107, 'INDEX', 'Orders', 'UX_Orders_User_IdempotencyKey', NULL, N'CREATE UNIQUE INDEX [UX_Orders_User_IdempotencyKey] ON [dbo].[Orders] ([UserId], [IdempotencyKey]) WHERE [IdempotencyKey] IS NOT NULL;'),
 (108, 'INDEX', 'ProductAttributeValues', 'UX_PAV_Attribute_Slug', NULL, N'CREATE UNIQUE INDEX [UX_PAV_Attribute_Slug] ON [dbo].[ProductAttributeValues] ([AttributeId], [Slug]) WHERE [Slug] IS NOT NULL;'),
 (109, 'INDEX', 'ProductSpecValues', 'IX_ProductSpecValues_AttributeValueId', NULL, N'CREATE INDEX [IX_ProductSpecValues_AttributeValueId] ON [dbo].[ProductSpecValues] ([AttributeValueId]);'),
 (110, 'INDEX', 'ProductSpecValues', 'IX_ProductSpecValues_Attribute_Number', NULL, N'CREATE INDEX [IX_ProductSpecValues_Attribute_Number] ON [dbo].[ProductSpecValues] ([AttributeId], [NumberValue]);'),
 (111, 'INDEX', 'ProductSpecValues', 'IX_ProductSpecValues_Attribute_Value', NULL, N'CREATE INDEX [IX_ProductSpecValues_Attribute_Value] ON [dbo].[ProductSpecValues] ([AttributeId], [AttributeValueId]);'),
 (112, 'INDEX', 'ProductSpecValues', 'UX_ProductSpecValues_Product_Attribute_Single', NULL, N'CREATE UNIQUE INDEX [UX_ProductSpecValues_Product_Attribute_Single] ON [dbo].[ProductSpecValues] ([ProductId], [AttributeId]) WHERE [AttributeValueId] IS NULL;'),
 (113, 'INDEX', 'ProductSpecValues', 'UX_ProductSpecValues_Product_Attribute_Value', NULL, N'CREATE UNIQUE INDEX [UX_ProductSpecValues_Product_Attribute_Value] ON [dbo].[ProductSpecValues] ([ProductId], [AttributeId], [AttributeValueId]) WHERE [AttributeValueId] IS NOT NULL;'),
 (114, 'INDEX', 'ProductVariants', 'IX_ProductVariants_ImageId', NULL, N'CREATE INDEX [IX_ProductVariants_ImageId] ON [dbo].[ProductVariants] ([ImageId]);'),
 (115, 'INDEX', 'ProductVariants', 'UX_ProductVariants_Barcode', NULL, N'CREATE UNIQUE INDEX [UX_ProductVariants_Barcode] ON [dbo].[ProductVariants] ([Barcode]) WHERE [Barcode] IS NOT NULL;'),
 (116, 'INDEX', 'ProductVariants', 'UX_ProductVariants_Product_Default', NULL, N'CREATE UNIQUE INDEX [UX_ProductVariants_Product_Default] ON [dbo].[ProductVariants] ([ProductId]) WHERE [IsDefault] = 1;'),
 (117, 'INDEX', 'ShoppingCartItems', 'IX_ShoppingCartItems_VariantId', NULL, N'CREATE INDEX [IX_ShoppingCartItems_VariantId] ON [dbo].[ShoppingCartItems] ([VariantId]);'),
 (118, 'INDEX', 'ShoppingCartItems', 'UX_ShoppingCartItems_Cart_Product_NoVariant', NULL, N'CREATE UNIQUE INDEX [UX_ShoppingCartItems_Cart_Product_NoVariant] ON [dbo].[ShoppingCartItems] ([ShoppingCartId], [ProductId]) WHERE [VariantId] IS NULL;'),
 (119, 'INDEX', 'ShoppingCartItems', 'UX_ShoppingCartItems_Cart_Variant', NULL, N'CREATE UNIQUE INDEX [UX_ShoppingCartItems_Cart_Variant] ON [dbo].[ShoppingCartItems] ([ShoppingCartId], [VariantId]) WHERE [VariantId] IS NOT NULL;');

/* Dữ liệu cấu hình — mục 3 tài liệu thiết kế ------------------------- */
CREATE TABLE #mg21_groups (Id int NOT NULL, Code varchar(50) COLLATE DATABASE_DEFAULT NOT NULL,
    Name nvarchar(100) COLLATE DATABASE_DEFAULT NOT NULL, Description nvarchar(500) COLLATE DATABASE_DEFAULT NULL,
    Icon varchar(50) COLLATE DATABASE_DEFAULT NULL, DisplayOrder int NOT NULL);
INSERT #mg21_groups VALUES   -- giống HasData của EF (00_schema_full.sql)
 (1, 'laptop',     N'Laptop',         N'Laptop văn phòng, gaming, đồ họa và máy trạm.',          'laptop',   1),
 (2, 'pc',         N'PC Gaming',      N'Máy tính để bàn lắp sẵn cho chơi game và làm việc.',     'pc-case',  2),
 (3, 'ghe-gaming', N'Ghế gaming',     N'Ghế gaming và ghế công thái học.',                       'armchair', 3),
 (4, 'chuot',      N'Chuột máy tính', N'Chuột gaming, chuột không dây và chuột công thái học.',  'mouse',    4),
 (5, 'ban-phim',   N'Bàn phím',       N'Bàn phím cơ, bàn phím không dây.',                       'keyboard', 5);

CREATE TABLE #mg21_roots (GroupCode varchar(50) COLLATE DATABASE_DEFAULT NOT NULL, Name nvarchar(100) COLLATE DATABASE_DEFAULT NOT NULL,
    Slug varchar(200) COLLATE DATABASE_DEFAULT NOT NULL, DisplayOrder int NOT NULL);
INSERT #mg21_roots VALUES
 ('pc',         N'PC Gaming',      'pc-gaming',      20),
 ('ghe-gaming', N'Ghế gaming',     'ghe-gaming',     30),
 ('chuot',      N'Chuột máy tính', 'chuot-may-tinh', 40),
 ('ban-phim',   N'Bàn phím',       'ban-phim',       50);

CREATE TABLE #mg21_attrs (Slug varchar(80) COLLATE DATABASE_DEFAULT NOT NULL PRIMARY KEY, Name nvarchar(50) COLLATE DATABASE_DEFAULT NOT NULL,
    DataType varchar(20) COLLATE DATABASE_DEFAULT NOT NULL, Unit nvarchar(20) COLLATE DATABASE_DEFAULT NULL,
    MinValue decimal(18,4) NULL, MaxValue decimal(18,4) NULL, Legacy bit NOT NULL);
INSERT #mg21_attrs VALUES
 ('cpu',          N'CPU',          'Option',      NULL,    NULL, NULL,  1),
 ('gpu',          N'GPU',          'Option',      NULL,    NULL, NULL,  1),
 ('ram',          N'RAM',          'Option',      NULL,    NULL, NULL,  1),
 ('ssd',          N'SSD',          'Option',      NULL,    NULL, NULL,  1),
 ('color',        N'Màu sắc',      'Option',      NULL,    NULL, NULL,  1),
 ('man-hinh',     N'Màn hình',     'Text',        NULL,    NULL, NULL,  0),
 ('pin',          N'Pin',          'Text',        NULL,    NULL, NULL,  0),
 ('khoi-luong',   N'Khối lượng',   'Text',        NULL,    NULL, NULL,  0),
 ('he-dieu-hanh', N'Hệ điều hành', 'Text',        NULL,    NULL, NULL,  0),
 ('cong-ket-noi', N'Cổng kết nối', 'Text',        NULL,    NULL, NULL,  0),
 ('mainboard',    N'Mainboard',    'Text',        NULL,    NULL, NULL,  0),
 ('psu',          N'Nguồn (PSU)',  'Text',        NULL,    NULL, NULL,  0),
 ('vo-case',      N'Vỏ case',      'Text',        NULL,    NULL, NULL,  0),
 ('chat-lieu',    N'Chất liệu',    'Option',      NULL,    NULL, NULL,  0),
 ('tai-trong',    N'Tải trọng',    'Number',      N'kg',   0,    300,   0),
 ('goc-nga',      N'Góc ngả',      'Number',      N'°',    90,   180,   0),
 ('tay-vin',      N'Tay vịn',      'Option',      NULL,    NULL, NULL,  0),
 ('goi-tua-co',   N'Gối tựa cổ',   'Boolean',     NULL,    NULL, NULL,  0),
 ('dpi',          N'DPI tối đa',   'Number',      N'DPI',  100,  50000, 0),
 ('ket-noi',      N'Kết nối',      'MultiOption', NULL,    NULL, NULL,  0),
 ('khoi-luong-g', N'Khối lượng',   'Number',      N'g',    1,    2000,  0),
 ('so-nut',       N'Số nút',       'Number',      N'nút',  1,    30,    0),
 ('layout',       N'Layout',       'Option',      NULL,    NULL, NULL,  0),
 ('switch',       N'Switch',       'Option',      NULL,    NULL, NULL,  0),
 ('hot-swap',     N'Hot swap',     'Boolean',     NULL,    NULL, NULL,  0),
 ('led',          N'Đèn LED',      'Option',      NULL,    NULL, NULL,  0),
 ('tinh-nang',    N'Tính năng',    'MultiOption', NULL,    NULL, NULL,  0);

CREATE TABLE #mg21_vals (AttrSlug varchar(80) COLLATE DATABASE_DEFAULT NOT NULL, Value nvarchar(100) COLLATE DATABASE_DEFAULT NOT NULL,
    Slug varchar(120) COLLATE DATABASE_DEFAULT NOT NULL, Ord int NOT NULL);
INSERT #mg21_vals VALUES
 ('chat-lieu', N'Da PU', 'da-pu', 1), ('chat-lieu', N'Lưới', 'luoi', 2), ('chat-lieu', N'Vải', 'vai', 3),
 ('tay-vin', N'Cố định', 'co-dinh', 1), ('tay-vin', N'2D', '2d', 2), ('tay-vin', N'3D', '3d', 3), ('tay-vin', N'4D', '4d', 4),
 ('ket-noi', N'USB', 'usb', 1), ('ket-noi', N'USB-C', 'usb-c', 2), ('ket-noi', N'Không dây 2.4GHz', 'khong-day-2-4ghz', 3), ('ket-noi', N'Bluetooth', 'bluetooth', 4),
 ('layout', N'Full size', 'full-size', 1), ('layout', N'TKL', 'tkl', 2), ('layout', N'75%', '75', 3), ('layout', N'68 phím', '68-phim', 4),
 ('switch', N'Red', 'red', 1), ('switch', N'Brown', 'brown', 2), ('switch', N'Blue', 'blue', 3), ('switch', N'Yellow', 'yellow', 4), ('switch', N'Linear', 'linear', 5),
 ('led', N'RGB', 'rgb', 1), ('led', N'Đơn sắc', 'don-sac', 2), ('led', N'Không LED', 'khong-led', 3),
 ('tinh-nang', N'Cuộn ngang', 'cuon-ngang', 1), ('tinh-nang', N'Silent click', 'silent-click', 2), ('tinh-nang', N'Núm xoay', 'num-xoay', 3);

CREATE TABLE #mg21_binds (GroupCode varchar(50) COLLATE DATABASE_DEFAULT NOT NULL, Ord int NOT NULL, AttrSlug varchar(80) COLLATE DATABASE_DEFAULT NOT NULL,
    Req bit NOT NULL, Flt bit NOT NULL, Cmp bit NOT NULL, Card bit NOT NULL, Var bit NOT NULL,
    Template nvarchar(100) COLLATE DATABASE_DEFAULT NULL, Section nvarchar(100) COLLATE DATABASE_DEFAULT NULL);
INSERT #mg21_binds VALUES
 ('laptop', 1, 'cpu',          0, 0, 1, 1, 1, NULL, N'Hiệu năng'),
 ('laptop', 2, 'gpu',          0, 0, 1, 1, 1, NULL, N'Hiệu năng'),
 ('laptop', 3, 'ram',          0, 0, 1, 1, 1, NULL, N'Hiệu năng'),
 ('laptop', 4, 'ssd',          0, 0, 1, 1, 1, NULL, N'Lưu trữ'),
 ('laptop', 5, 'man-hinh',     0, 0, 1, 0, 0, NULL, N'Màn hình'),
 ('laptop', 6, 'pin',          0, 0, 1, 0, 0, NULL, N'Pin & khối lượng'),
 ('laptop', 7, 'khoi-luong',   0, 0, 1, 0, 0, NULL, N'Pin & khối lượng'),
 ('laptop', 8, 'he-dieu-hanh', 0, 0, 1, 0, 0, NULL, N'Phần mềm'),
 ('laptop', 9, 'cong-ket-noi', 0, 0, 1, 0, 0, NULL, N'Kết nối'),
 ('laptop', 10, 'color',       0, 0, 0, 0, 1, NULL, N'Thiết kế'),
 ('pc', 1, 'cpu',       1, 1, 1, 1, 0, NULL,          N'Hiệu năng'),
 ('pc', 2, 'gpu',       1, 1, 1, 1, 0, NULL,          N'Hiệu năng'),
 ('pc', 3, 'ram',       1, 1, 1, 1, 0, N'RAM {value}', N'Hiệu năng'),
 ('pc', 4, 'ssd',       1, 1, 1, 1, 0, N'SSD {value}', N'Lưu trữ'),
 ('pc', 5, 'mainboard', 0, 0, 1, 0, 0, NULL,          N'Linh kiện'),
 ('pc', 6, 'psu',       0, 0, 1, 0, 0, NULL,          N'Linh kiện'),
 ('pc', 7, 'vo-case',   0, 0, 1, 0, 0, NULL,          N'Linh kiện'),
 ('pc', 8, 'color',     0, 0, 0, 0, 1, NULL,          N'Thiết kế'),
 ('ghe-gaming', 1, 'chat-lieu',  1, 1, 1, 1, 0, NULL,                  N'Chất liệu'),
 ('ghe-gaming', 2, 'color',      0, 1, 1, 1, 1, NULL,                  N'Chất liệu'),
 ('ghe-gaming', 3, 'goi-tua-co', 0, 1, 1, 1, 0, N'Gối tựa cổ',         N'Tiện nghi'),
 ('ghe-gaming', 4, 'tay-vin',    0, 1, 1, 1, 0, N'Tay vịn {value}',    N'Tiện nghi'),
 ('ghe-gaming', 5, 'goc-nga',    0, 1, 1, 1, 0, N'Ngả {value}°',       N'Tiện nghi'),
 ('ghe-gaming', 6, 'tai-trong',  1, 1, 1, 1, 0, N'Tải trọng {value}kg', N'Kích thước & tải trọng'),
 ('chuot', 1, 'so-nut',       0, 1, 1, 1, 0, N'{value} nút', N'Thiết kế'),
 ('chuot', 2, 'khoi-luong-g', 0, 1, 1, 1, 0, N'{value}g',    N'Thiết kế'),
 ('chuot', 3, 'tinh-nang',    0, 1, 1, 1, 0, NULL,           N'Thiết kế'),
 ('chuot', 4, 'dpi',          1, 1, 1, 1, 0, N'{value} DPI', N'Cảm biến'),
 ('chuot', 5, 'ket-noi',      1, 1, 1, 1, 0, NULL,           N'Kết nối'),
 ('chuot', 6, 'color',        0, 0, 0, 0, 1, NULL,           N'Thiết kế'),
 ('ban-phim', 1, 'layout',    0, 1, 1, 1, 0, NULL,              N'Thiết kế'),
 ('ban-phim', 2, 'tinh-nang', 0, 1, 1, 1, 0, NULL,              N'Thiết kế'),
 ('ban-phim', 3, 'switch',    0, 1, 1, 1, 1, N'{value} switch', N'Switch'),
 ('ban-phim', 4, 'hot-swap',  0, 1, 1, 1, 0, N'Hot swap',       N'Switch'),
 ('ban-phim', 5, 'led',       0, 1, 1, 1, 0, N'LED {value}',    N'Thiết kế'),
 ('ban-phim', 6, 'ket-noi',   1, 1, 1, 1, 0, NULL,              N'Kết nối'),
 ('ban-phim', 7, 'color',     0, 0, 0, 0, 1, NULL,              N'Thiết kế');

/* Thủ tục tạm (sống đến hết phiên, không bị ROLLBACK) ----------------- */
IF OBJECT_ID(N'tempdb..#mg21_ddl_state') IS NOT NULL DROP PROCEDURE #mg21_ddl_state;
EXEC (N'CREATE PROCEDURE #mg21_ddl_state AS
BEGIN
    SET NOCOUNT ON;
    UPDATE d SET
        Present = CASE d.Kind
            WHEN ''TABLE''  THEN CASE WHEN OBJECT_ID(N''dbo.'' + d.Name, N''U'') IS NULL THEN 0 ELSE 1 END
            WHEN ''COLUMN'' THEN CASE WHEN COL_LENGTH(N''dbo.'' + d.Tbl, d.Name) IS NULL THEN 0 ELSE 1 END
            WHEN ''INDEX''  THEN CASE WHEN EXISTS (SELECT 1 FROM sys.indexes i WHERE i.object_id = OBJECT_ID(N''dbo.'' + d.Tbl) AND i.name = d.Name) THEN 1 ELSE 0 END
            ELSE CASE WHEN EXISTS (SELECT 1 FROM sys.objects o WHERE o.name = d.Name AND o.parent_object_id = OBJECT_ID(N''dbo.'' + d.Tbl)) THEN 1 ELSE 0 END
        END,
        Actual = CASE WHEN d.Kind = ''COLUMN'' THEN (
            SELECT TYPE_NAME(c.user_type_id)
                 + CASE WHEN TYPE_NAME(c.user_type_id) IN (''varchar'', ''char'', ''varbinary'', ''binary'')
                             THEN ''('' + CASE WHEN c.max_length = -1 THEN ''max'' ELSE CAST(c.max_length AS varchar(10)) END + '')''
                        WHEN TYPE_NAME(c.user_type_id) IN (''nvarchar'', ''nchar'')
                             THEN ''('' + CASE WHEN c.max_length = -1 THEN ''max'' ELSE CAST(c.max_length / 2 AS varchar(10)) END + '')''
                        WHEN TYPE_NAME(c.user_type_id) IN (''decimal'', ''numeric'')
                             THEN ''('' + CAST(c.precision AS varchar(5)) + '','' + CAST(c.scale AS varchar(5)) + '')''
                        ELSE '''' END
                 + CASE WHEN c.is_nullable = 1 THEN '' NULL'' ELSE '' NOT NULL'' END
            FROM sys.columns c WHERE c.object_id = OBJECT_ID(N''dbo.'' + d.Tbl) AND c.name = d.Name) END
    FROM #mg21_ddl d;
END');

IF OBJECT_ID(N'tempdb..#mg21_report') IS NOT NULL DROP PROCEDURE #mg21_report;
EXEC (N'CREATE PROCEDURE #mg21_report @Phase nvarchar(20) AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @hasGroup bit = CASE WHEN COL_LENGTH(N''dbo.Categories'', N''GroupId'') IS NOT NULL
                                  AND OBJECT_ID(N''dbo.ProductGroups'', N''U'') IS NOT NULL THEN 1 ELSE 0 END;
    DECLARE @lapP nvarchar(400) = CASE WHEN @hasGroup = 1
        THEN N''(p.CategoryId IS NULL OR c.GroupId IS NULL OR c.GroupId = (SELECT TOP 1 Id FROM dbo.ProductGroups WHERE Code = ''''laptop''''))''
        ELSE N''1 = 1'' END;
    DECLARE @lapC nvarchar(400) = CASE WHEN @hasGroup = 1
        THEN N''(c.GroupId IS NULL OR c.GroupId = (SELECT TOP 1 Id FROM dbo.ProductGroups WHERE Code = ''''laptop''''))''
        ELSE N''1 = 1'' END;
    DECLARE @sql nvarchar(max) = N''
    ;WITH lp AS (SELECT p.Id, p.Slug, p.Name, p.Price, p.Discount, p.CategoryId, p.BrandId, p.InStock, p.IsActive
                 FROM dbo.Products p LEFT JOIN dbo.Categories c ON c.Id = p.CategoryId WHERE '' + @lapP + N''),
          lc AS (SELECT c.Id, c.Slug, c.ParentId FROM dbo.Categories c WHERE '' + @lapC + N'')
    INSERT #mg21_snap
    SELECT @Phase,
        (SELECT COUNT(*) FROM dbo.Products),
        (SELECT COUNT(*) FROM lp),
        (SELECT COUNT(*) FROM dbo.Categories),
        (SELECT COUNT(*) FROM lc),
        (SELECT COUNT(*) FROM dbo.Inventories),
        '' + CASE WHEN COL_LENGTH(N''dbo.Inventories'', N''VariantId'') IS NULL THEN N''NULL''
                  ELSE N''(SELECT COUNT(*) FROM dbo.Inventories WHERE VariantId IS NOT NULL)'' END + N'',
        (SELECT COUNT(*) FROM dbo.ProductVariants),
        (SELECT COUNT(*) FROM dbo.Orders),
        (SELECT COUNT(*) FROM dbo.OrderItems),
        '' + CASE WHEN OBJECT_ID(N''dbo.ProductGroups'', N''U'') IS NULL THEN N''NULL'' ELSE N''(SELECT COUNT(*) FROM dbo.ProductGroups)'' END + N'',
        (SELECT COUNT(*) FROM dbo.ProductAttributes),
        (SELECT COUNT(*) FROM dbo.ProductAttributeValues),
        '' + CASE WHEN OBJECT_ID(N''dbo.CategoryAttributes'', N''U'') IS NULL THEN N''NULL'' ELSE N''(SELECT COUNT(*) FROM dbo.CategoryAttributes)'' END + N'',
        (SELECT CHECKSUM_AGG(BINARY_CHECKSUM(Id, Slug, Name, Price, Discount, CategoryId, BrandId, InStock, IsActive)) FROM lp),
        LEFT(CONVERT(varchar(70), HASHBYTES(''''SHA2_256'''', (SELECT CONCAT(Id, ''''|'''', Slug, ''''|'''', Name, ''''|'''', Price, ''''|'''', Discount, ''''|'''', CategoryId, ''''|'''', BrandId, ''''|'''', InStock, ''''|'''', CAST(IsActive AS int), '''';'''')
                     FROM lp ORDER BY Id FOR XML PATH(''''''''), TYPE).value(''''.'''', ''''nvarchar(max)'''')), 1), 18),
        (SELECT CHECKSUM_AGG(BINARY_CHECKSUM(Id, Slug, Name, Price, Discount, CategoryId, BrandId, InStock, IsActive)) FROM dbo.Products),
        (SELECT CHECKSUM_AGG(BINARY_CHECKSUM(Id, Slug, ParentId)) FROM lc),
        LEFT(CONVERT(varchar(70), HASHBYTES(''''SHA2_256'''', (SELECT CONCAT(Id, ''''|'''', Slug, ''''|'''', ParentId, '''';'''')
                     FROM lc ORDER BY Id FOR XML PATH(''''''''), TYPE).value(''''.'''', ''''nvarchar(max)'''')), 1), 18);'';
    EXEC sp_executesql @sql, N''@Phase nvarchar(20)'', @Phase = @Phase;
    SELECT Phase, Products, Laptops, Categories, LaptopCategories, Inventories, VariantInventories, Variants,
           Orders, OrderItems, Groups, Attributes, AttributeValues, GroupAttributes
    FROM #mg21_snap WHERE Phase = @Phase;
    SELECT Phase, FpLaptops, ShaLaptops, FpAllProducts, FpLaptopCategories, ShaLaptopCategories
    FROM #mg21_snap WHERE Phase = @Phase;
END');

/* ---------------------------------------------------------------------
   Số liệu TRƯỚC
   --------------------------------------------------------------------- */
INSERT #mg21_ctx (Mode, MaxVariantIdBefore, MaxInventoryIdBefore, MaxCategoryIdBefore, MaxAttributeIdBefore,
                  MaxAttributeValueIdBefore, MaxInventoryHistoryIdBefore, HadProductGroups)
SELECT @Mode,
       ISNULL((SELECT MAX(Id) FROM dbo.ProductVariants), 0),
       ISNULL((SELECT MAX(Id) FROM dbo.Inventories), 0),
       ISNULL((SELECT MAX(Id) FROM dbo.Categories), 0),
       ISNULL((SELECT MAX(Id) FROM dbo.ProductAttributes), 0),
       ISNULL((SELECT MAX(Id) FROM dbo.ProductAttributeValues), 0),
       ISNULL((SELECT MAX(Id) FROM dbo.InventoryHistories), 0),
       CASE WHEN OBJECT_ID(N'dbo.ProductGroups', N'U') IS NULL THEN 0 ELSE 1 END;

PRINT N'';
PRINT N'--- SỐ LIỆU TRƯỚC (Laptops = sản phẩm nhóm laptop hoặc chưa có nhóm; Fp/Sha = dấu vân tay dữ liệu laptop) ---';
EXEC #mg21_report N'TRƯỚC';

EXEC #mg21_ddl_state;
UPDATE #mg21_ctx SET PresentBefore = (SELECT COUNT(*) FROM #mg21_ddl WHERE Present = 1);

/* ---------------------------------------------------------------------
   Kiểm tra trước — Blocking = 1 chặn apply
   --------------------------------------------------------------------- */
DECLARE @s nvarchar(max);
DECLARE @invNoVar nvarchar(60)  = CASE WHEN COL_LENGTH(N'dbo.Inventories', N'VariantId') IS NULL THEN N'' ELSE N' WHERE VariantId IS NULL' END;
DECLARE @cartNoVar nvarchar(60) = CASE WHEN COL_LENGTH(N'dbo.ShoppingCartItems', N'VariantId') IS NULL THEN N'' ELSE N' WHERE VariantId IS NULL' END;

SET @s = N'INSERT #mg21_issue (Code, Blocking, Detail)
SELECT ''INV_DUP'', 1, CONCAT(N''Sản phẩm Id '', ProductId, N'' có '', COUNT(*), N'' dòng Inventories cấp sản phẩm (Inventories.Id: '',
       STRING_AGG(CAST(Id AS nvarchar(20)), N'',''), N'') — giữ 1 dòng, chuyển phần còn lại bằng tay rồi chạy lại'')
FROM dbo.Inventories' + @invNoVar + N' GROUP BY ProductId HAVING COUNT(*) > 1 ORDER BY ProductId;';
EXEC sp_executesql @s;

INSERT #mg21_issue (Code, Blocking, Detail)
SELECT 'INV_NEG', 1, CONCAT(N'Inventories.Id ', Id, N' (sản phẩm ', ProductId, N'): CurrentStock = ', CurrentStock,
       N' < 0 — CHECK CK_Inventories_CurrentStock_NonNegative sẽ lỗi; kiểm kê/điều chỉnh về >= 0 trước')
FROM dbo.Inventories WHERE CurrentStock < 0 ORDER BY Id;

SET @s = N'INSERT #mg21_issue (Code, Blocking, Detail)
SELECT ''CART_DUP'', 1, CONCAT(N''Giỏ '', ShoppingCartId, N'' có '', COUNT(*), N'' dòng cho sản phẩm '', ProductId,
       N'' (ShoppingCartItems.Id: '', STRING_AGG(CAST(Id AS nvarchar(20)), N'',''), N'') — gộp số lượng vào 1 dòng trước'')
FROM dbo.ShoppingCartItems' + @cartNoVar + N' GROUP BY ShoppingCartId, ProductId HAVING COUNT(*) > 1 ORDER BY ShoppingCartId, ProductId;';
EXEC sp_executesql @s;

INSERT #mg21_issue (Code, Blocking, Detail)
SELECT 'BARCODE_DUP', 1, CONCAT(N'Barcode ''', Barcode, N''' dùng cho ', COUNT(*), N' biến thể (Id: ',
       STRING_AGG(CAST(Id AS nvarchar(20)), N','), N')')
FROM dbo.ProductVariants WHERE Barcode IS NOT NULL GROUP BY Barcode HAVING COUNT(*) > 1 ORDER BY Barcode;

INSERT #mg21_issue (Code, Blocking, Detail)
SELECT 'VARIANT_PRICE', 1, CONCAT(N'Biến thể Id ', Id, N' (SKU ', SKU, N', sản phẩm ', ProductId, N'): Price = ', Price,
       N', CompareAtPrice = ', ISNULL(CAST(CompareAtPrice AS nvarchar(30)), N'NULL'), N' — cần Price >= 0 và CompareAtPrice >= Price')
FROM dbo.ProductVariants WHERE Price < 0 OR CompareAtPrice < Price ORDER BY Id;

IF COL_LENGTH(N'dbo.ProductAttributeValues', N'Slug') IS NOT NULL
BEGIN
    SET @s = N'INSERT #mg21_issue (Code, Blocking, Detail)
    SELECT ''PAV_SLUG'', 1, CONCAT(N''Thuộc tính '', a.Slug, N'': cần thêm giá trị "'', d.Value, N''" với slug '''''', d.Slug,
           N'''''' nhưng slug này đang thuộc giá trị "'', o.Value, N''" (Id '', o.Id, N'')'')
    FROM #mg21_vals d
    JOIN dbo.ProductAttributes a ON a.Slug = d.AttrSlug
    JOIN dbo.ProductAttributeValues o ON o.AttributeId = a.Id AND o.Slug = d.Slug
    WHERE NOT EXISTS (SELECT 1 FROM dbo.ProductAttributeValues v WHERE v.AttributeId = a.Id AND v.Value = d.Value);';
    EXEC sp_executesql @s;
END

EXEC #mg21_ddl_state;
INSERT #mg21_issue (Code, Blocking, Detail)
SELECT 'COL_TYPE', 1, CONCAT(N'Cột dbo.', Tbl, N'.', Name, N' đã có nhưng kiểu là ', Actual, N', cần ', Spec)
FROM #mg21_ddl WHERE Kind = 'COLUMN' AND Present = 1 AND Actual <> Spec;

-- Cảnh báo (không chặn)
IF OBJECT_ID(N'dbo.ProductGroups', N'U') IS NOT NULL
BEGIN
    SET @s = N'INSERT #mg21_issue (Code, Blocking, Detail)
    SELECT ''GROUP_ID'', 0, CONCAT(N''Nhóm '', g.Code, N'' cần Id '', g.Id, N'' nhưng Id đó đang là nhóm '', x.Code, N'' — sẽ thêm '', g.Code, N'' với Id tự tăng'')
    FROM #mg21_groups g JOIN dbo.ProductGroups x ON x.Id = g.Id AND x.Code <> g.Code
    WHERE NOT EXISTS (SELECT 1 FROM dbo.ProductGroups y WHERE y.Code = g.Code);';
    EXEC sp_executesql @s;
END
INSERT #mg21_issue (Code, Blocking, Detail)
SELECT 'VARIANT_NEG_STOCK', 0, CONCAT(N'Biến thể Id ', Id, N' (SKU ', SKU, N'): StockQuantity = ', StockQuantity, N' < 0 → dòng tồn kho mới = 0')
FROM dbo.ProductVariants WHERE StockQuantity < 0 ORDER BY Id;

DECLARE @blocking int = (SELECT COUNT(*) FROM #mg21_issue WHERE Blocking = 1);
DECLARE @warnings int = (SELECT COUNT(*) FROM #mg21_issue WHERE Blocking = 0);

PRINT N'';
PRINT N'--- KIỂM TRA TRƯỚC: ' + CAST(@blocking AS nvarchar(10)) + N' lỗi chặn, ' + CAST(@warnings AS nvarchar(10)) + N' cảnh báo ---';
IF EXISTS (SELECT 1 FROM #mg21_issue)
BEGIN
    SELECT Code, Blocking, Total = COUNT(*) FROM #mg21_issue GROUP BY Code, Blocking ORDER BY Blocking DESC, Code;
    SELECT Code, Detail FROM (SELECT Code, Blocking, Seq, Detail, rn = ROW_NUMBER() OVER (PARTITION BY Code ORDER BY Seq) FROM #mg21_issue) x
    WHERE rn <= 30 ORDER BY Blocking DESC, Code, Seq;
END

PRINT N'';
DECLARE @planMsg nvarchar(400) = N'--- KẾ HOẠCH SCHEMA: ' + CAST((SELECT COUNT(*) FROM #mg21_ddl WHERE Present = 0 AND Ddl IS NOT NULL) AS nvarchar(10))
    + N' đối tượng cần tạo (' + CAST((SELECT COUNT(*) FROM #mg21_ddl WHERE Present = 1) AS nvarchar(10)) + N'/'
    + CAST((SELECT COUNT(*) FROM #mg21_ddl) AS nvarchar(10)) + N' đã có) ---';
PRINT @planMsg;
IF EXISTS (SELECT 1 FROM #mg21_ddl WHERE Present = 0 AND Ddl IS NOT NULL)
    SELECT Seq, Kind, [Table] = Tbl, Name, Spec FROM #mg21_ddl WHERE Present = 0 AND Ddl IS NOT NULL ORDER BY Seq;

IF @blocking > 0
BEGIN
    DECLARE @bm nvarchar(400) = N'21: ' + CAST(@blocking AS nvarchar(10)) + N' lỗi chặn (xem danh sách ở trên). '
        + CASE WHEN @Mode = N'apply' THEN N'APPLY bị từ chối' ELSE N'Dry-run dừng ở đây' END
        + N' — DB KHÔNG thay đổi. Sửa dữ liệu rồi chạy lại.';
    THROW 52110, @bm, 1;
END

BEGIN TRANSACTION;
EXEC sp_set_session_context N'mg21.step', 1;
PRINT N'';
PRINT N'BEGIN TRANSACTION — bước 1/5 xong (kiểm tra trước).';
GO

/* =====================================================================
   Bước 2 — schema
   ===================================================================== */
IF @@TRANCOUNT <> 1 OR ISNULL(CAST(SESSION_CONTEXT(N'mg21.step') AS int), 0) <> 1
BEGIN
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    RAISERROR(N'21: bước trước chưa hoàn tất — đã ROLLBACK, dừng. DB không thay đổi.', 16, 1);
    SET NOEXEC ON;
END
SET NOCOUNT ON;
SET XACT_ABORT ON;

PRINT N'';
PRINT N'--- BƯỚC 2: SCHEMA ---';
DECLARE @seq int, @kind varchar(10), @tbl sysname, @name sysname, @ddl nvarchar(max), @made int = 0;
EXEC #mg21_ddl_state;
DECLARE ddl_cur CURSOR LOCAL FAST_FORWARD FOR
    SELECT Seq, Kind, Tbl, Name, Ddl FROM #mg21_ddl WHERE Present = 0 AND Ddl IS NOT NULL ORDER BY Seq;
OPEN ddl_cur;
FETCH NEXT FROM ddl_cur INTO @seq, @kind, @tbl, @name, @ddl;
WHILE @@FETCH_STATUS = 0
BEGIN
    PRINT N'  + ' + @kind + N' ' + @tbl + CASE WHEN @kind = 'TABLE' THEN N'' ELSE N'.' + @name END;
    EXEC sp_executesql @ddl;
    SET @made += 1;
    FETCH NEXT FROM ddl_cur INTO @seq, @kind, @tbl, @name, @ddl;
END
CLOSE ddl_cur;
DEALLOCATE ddl_cur;
INSERT #mg21_log (Step, Rows, Note) VALUES (N'Schema: đối tượng tạo mới', @made, NULL);
PRINT N'  Đã tạo ' + CAST(@made AS nvarchar(10)) + N' đối tượng.';

-- Dấu nâng cấp (dùng cho rollback): chỉ ghi khi chính lần chạy này tạo bảng ProductGroups
IF (SELECT HadProductGroups FROM #mg21_ctx) = 0
   AND NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE major_id = OBJECT_ID(N'dbo.ProductGroups') AND minor_id = 0 AND name = N'ELS21_MaxVariantIdBefore')
BEGIN
    DECLARE @v1 int, @v2 int, @v3 int, @v4 int, @v5 int, @v6 int, @v7 int, @at nvarchar(30) = CONVERT(nvarchar(30), SYSUTCDATETIME(), 126);
    SELECT @v1 = MaxVariantIdBefore, @v2 = MaxInventoryIdBefore, @v3 = MaxCategoryIdBefore,
           @v4 = MaxAttributeIdBefore, @v5 = MaxAttributeValueIdBefore,
           @v6 = MaxInventoryHistoryIdBefore, @v7 = PresentBefore FROM #mg21_ctx;
    EXEC sp_addextendedproperty N'ELS21_AppliedAtUtc', @at, N'SCHEMA', N'dbo', N'TABLE', N'ProductGroups';
    EXEC sp_addextendedproperty N'ELS21_MaxVariantIdBefore', @v1, N'SCHEMA', N'dbo', N'TABLE', N'ProductGroups';
    EXEC sp_addextendedproperty N'ELS21_MaxInventoryIdBefore', @v2, N'SCHEMA', N'dbo', N'TABLE', N'ProductGroups';
    EXEC sp_addextendedproperty N'ELS21_MaxCategoryIdBefore', @v3, N'SCHEMA', N'dbo', N'TABLE', N'ProductGroups';
    EXEC sp_addextendedproperty N'ELS21_MaxAttributeIdBefore', @v4, N'SCHEMA', N'dbo', N'TABLE', N'ProductGroups';
    EXEC sp_addextendedproperty N'ELS21_MaxAttributeValueIdBefore', @v5, N'SCHEMA', N'dbo', N'TABLE', N'ProductGroups';
    EXEC sp_addextendedproperty N'ELS21_MaxInventoryHistoryIdBefore', @v6, N'SCHEMA', N'dbo', N'TABLE', N'ProductGroups';
    EXEC sp_addextendedproperty N'ELS21_DdlPresentBefore', @v7, N'SCHEMA', N'dbo', N'TABLE', N'ProductGroups';
    PRINT N'  Ghi dấu nâng cấp (extended property ELS21_* trên dbo.ProductGroups) cho script rollback.';
END

EXEC sp_set_session_context N'mg21.step', 2;
GO

/* =====================================================================
   Bước 3 — dữ liệu cấu hình
   ===================================================================== */
IF @@TRANCOUNT <> 1 OR ISNULL(CAST(SESSION_CONTEXT(N'mg21.step') AS int), 0) <> 2
BEGIN
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    RAISERROR(N'21: bước trước chưa hoàn tất — đã ROLLBACK, dừng. DB không thay đổi.', 16, 1);
    SET NOEXEC ON;
END
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @n int, @msg nvarchar(max);
PRINT N'';
PRINT N'--- BƯỚC 3: DỮ LIỆU CẤU HÌNH ---';

/* 3.1 Nhóm: Id cố định 1–5, khớp theo Code */
DECLARE @newGroups TABLE (Id int, Code varchar(50));
IF EXISTS (SELECT 1 FROM #mg21_groups g
           WHERE NOT EXISTS (SELECT 1 FROM dbo.ProductGroups x WHERE x.Code = g.Code)
             AND NOT EXISTS (SELECT 1 FROM dbo.ProductGroups x WHERE x.Id = g.Id))
BEGIN
    SET IDENTITY_INSERT dbo.ProductGroups ON;
    INSERT dbo.ProductGroups (Id, Code, Name, Description, Icon, DisplayOrder, IsActive, CreatedAt, UpdatedAt)
    OUTPUT inserted.Id, inserted.Code INTO @newGroups
    SELECT g.Id, g.Code, g.Name, g.Description, g.Icon, g.DisplayOrder, 1, '2026-12-18T00:00:00', NULL
    FROM #mg21_groups g
    WHERE NOT EXISTS (SELECT 1 FROM dbo.ProductGroups x WHERE x.Code = g.Code)
      AND NOT EXISTS (SELECT 1 FROM dbo.ProductGroups x WHERE x.Id = g.Id);
    SET IDENTITY_INSERT dbo.ProductGroups OFF;
END
INSERT dbo.ProductGroups (Code, Name, Description, Icon, DisplayOrder, IsActive, CreatedAt, UpdatedAt)
OUTPUT inserted.Id, inserted.Code INTO @newGroups
SELECT g.Code, g.Name, g.Description, g.Icon, g.DisplayOrder, 1, '2026-12-18T00:00:00', NULL
FROM #mg21_groups g WHERE NOT EXISTS (SELECT 1 FROM dbo.ProductGroups x WHERE x.Code = g.Code);
SET @n = (SELECT COUNT(*) FROM @newGroups);
INSERT #mg21_log (Step, Rows, Note) VALUES (N'ProductGroups thêm mới', @n,
    (SELECT STRING_AGG(CONCAT(Code, N'=', Id), N', ') FROM @newGroups));
SET @msg = N'  ProductGroups: thêm ' + CAST(@n AS nvarchar(10)) + ISNULL(N' (' + (SELECT STRING_AGG(CONCAT(Code, N'=', Id), N', ') FROM @newGroups) + N')', N'');
PRINT @msg;
IF EXISTS (SELECT 1 FROM dbo.ProductGroups x JOIN #mg21_groups g ON g.Code = x.Code WHERE x.Id <> g.Id)
BEGIN
    PRINT N'  CẢNH BÁO: nhóm có Id khác thiết kế (API dùng Code nên vẫn chạy):';
    SELECT x.Code, x.Id AS ActualId, g.Id AS DesignId FROM dbo.ProductGroups x JOIN #mg21_groups g ON g.Code = x.Code WHERE x.Id <> g.Id;
END

DECLARE @LaptopId int = (SELECT Id FROM dbo.ProductGroups WHERE Code = 'laptop');

/* 3.2 Danh mục hiện có → laptop */
DECLARE @touched TABLE (Id int, Slug varchar(200), Name nvarchar(100), IsDeleted bit);
UPDATE dbo.Categories SET GroupId = @LaptopId
OUTPUT inserted.Id, inserted.Slug, inserted.Name, inserted.IsDeleted INTO @touched
WHERE GroupId IS NULL;
SET @n = @@ROWCOUNT;
INSERT #mg21_log (Step, Rows, Note) VALUES (N'Categories gán GroupId = laptop', @n, NULL);
PRINT N'  Categories gán GroupId = ' + CAST(@LaptopId AS nvarchar(10)) + N' (laptop): ' + CAST(@n AS nvarchar(10)) + N' danh mục';
IF @n > 0
    SELECT Id, Slug, Name, IsDeleted FROM @touched ORDER BY Id;

/* 3.3 Danh mục gốc cho nhóm mới (khoá = slug, không ghi đè) */
DECLARE @roots TABLE (GroupCode varchar(50), Name nvarchar(100), Slug varchar(200), DisplayOrder int,
                      GroupId int, ExistingId int, ExistingGroupId int, NameClashId int, Status nvarchar(40), NewId int);
INSERT @roots (GroupCode, Name, Slug, DisplayOrder, GroupId, ExistingId, ExistingGroupId, NameClashId)
SELECT r.GroupCode, r.Name, r.Slug, r.DisplayOrder, g.Id, c.Id, c.GroupId, nc.Id
FROM #mg21_roots r
LEFT JOIN dbo.ProductGroups g ON g.Code = r.GroupCode
OUTER APPLY (SELECT TOP 1 x.Id, x.GroupId FROM dbo.Categories x WHERE x.Slug = r.Slug AND x.IsDeleted = 0 ORDER BY x.Id) c
OUTER APPLY (SELECT TOP 1 x.Id FROM dbo.Categories x WHERE x.ParentId IS NULL AND x.Name = r.Name AND x.IsDeleted = 0 AND x.Slug <> r.Slug ORDER BY x.Id) nc;
UPDATE @roots SET Status = CASE
    WHEN GroupId IS NULL THEN N'BỎ QUA: thiếu nhóm'
    WHEN ExistingId IS NOT NULL AND ExistingGroupId = GroupId THEN N'đã có'
    WHEN ExistingId IS NOT NULL THEN N'XUNG ĐỘT: slug thuộc danh mục ' + CAST(ExistingId AS nvarchar(10)) + N' nhóm ' + ISNULL(CAST(ExistingGroupId AS nvarchar(10)), N'NULL')
    WHEN NameClashId IS NOT NULL THEN N'XUNG ĐỘT: tên trùng danh mục gốc ' + CAST(NameClashId AS nvarchar(10))
    ELSE N'thêm mới' END;
DECLARE @newCats TABLE (Id int, Slug varchar(200));
INSERT dbo.Categories (Name, Slug, Description, ParentId, GroupId, IsActive, DisplayOrder, CreatedBy, IsDeleted)
OUTPUT inserted.Id, inserted.Slug INTO @newCats
SELECT Name, Slug, NULL, NULL, GroupId, 1, DisplayOrder, N'21_catalog_multigroup', 0 FROM @roots WHERE Status = N'thêm mới';
UPDATE r SET NewId = n.Id FROM @roots r JOIN @newCats n ON n.Slug = r.Slug;
SET @n = (SELECT COUNT(*) FROM @newCats);
INSERT #mg21_log (Step, Rows, Note) VALUES (N'Danh mục gốc nhóm mới thêm', @n,
    (SELECT STRING_AGG(Slug, ', ') FROM @roots WHERE Status LIKE N'XUNG ĐỘT%' OR Status LIKE N'BỎ QUA%'));
PRINT N'  Danh mục gốc nhóm mới: thêm ' + CAST(@n AS nvarchar(10));
SELECT GroupCode, Slug, Name, Status, CategoryId = ISNULL(NewId, ExistingId) FROM @roots ORDER BY DisplayOrder;

/* 3.4 Thuộc tính (khoá = Slug) */
DECLARE @newAttrs TABLE (Id int, Slug varchar(80));
INSERT dbo.ProductAttributes (Name, Slug, IsActive, DataType, Unit, Description, MinValue, MaxValue)
OUTPUT inserted.Id, inserted.Slug INTO @newAttrs
SELECT a.Name, a.Slug, 1, a.DataType, a.Unit, NULL, a.MinValue, a.MaxValue
FROM #mg21_attrs a WHERE NOT EXISTS (SELECT 1 FROM dbo.ProductAttributes x WHERE x.Slug = a.Slug);
SET @n = @@ROWCOUNT;
INSERT #mg21_log (Step, Rows, Note) VALUES (N'ProductAttributes thêm mới', @n, NULL);
SET @msg = N'  ProductAttributes: thêm ' + CAST(@n AS nvarchar(10)) + ISNULL(N' (' + (SELECT STRING_AGG(Slug, ', ') FROM @newAttrs) + N')', N'');
PRINT @msg;

UPDATE x SET DataType = 'Option'
FROM dbo.ProductAttributes x JOIN #mg21_attrs a ON a.Slug = x.Slug AND a.Legacy = 1
WHERE x.DataType <> 'Option';
SET @n = @@ROWCOUNT;
INSERT #mg21_log (Step, Rows, Note) VALUES (N'Thuộc tính cũ đặt DataType = Option', @n, NULL);
SET @msg = N'  Thuộc tính cũ (cpu/gpu/ram/ssd/color) đổi DataType về Option: ' + CAST(@n AS nvarchar(10))
    + N' (giữ Id: ' + ISNULL((SELECT STRING_AGG(CONCAT(x.Slug, N'=', x.Id), N', ') FROM dbo.ProductAttributes x JOIN #mg21_attrs a ON a.Slug = x.Slug AND a.Legacy = 1), N'') + N')';
PRINT @msg;

IF EXISTS (SELECT 1 FROM dbo.ProductAttributes x JOIN #mg21_attrs a ON a.Slug = x.Slug
           WHERE x.DataType <> a.DataType OR ISNULL(x.Unit, N'') <> ISNULL(a.Unit, N'')
              OR ISNULL(x.MinValue, -1) <> ISNULL(a.MinValue, -1) OR ISNULL(x.MaxValue, -1) <> ISNULL(a.MaxValue, -1))
BEGIN
    PRINT N'  CẢNH BÁO: thuộc tính đã có khác thiết kế — giữ nguyên, không ghi đè:';
    SELECT x.Id, x.Slug, x.DataType, DesignDataType = a.DataType, x.Unit, DesignUnit = a.Unit, x.MinValue, x.MaxValue
    FROM dbo.ProductAttributes x JOIN #mg21_attrs a ON a.Slug = x.Slug
    WHERE x.DataType <> a.DataType OR ISNULL(x.Unit, N'') <> ISNULL(a.Unit, N'')
       OR ISNULL(x.MinValue, -1) <> ISNULL(a.MinValue, -1) OR ISNULL(x.MaxValue, -1) <> ISNULL(a.MaxValue, -1);
END

/* 3.5 Giá trị thuộc tính (khoá = AttributeId + Value) */
UPDATE v SET Slug = d.Slug
FROM dbo.ProductAttributeValues v
JOIN dbo.ProductAttributes a ON a.Id = v.AttributeId
JOIN #mg21_vals d ON d.AttrSlug = a.Slug AND d.Value = v.Value
WHERE v.Slug IS NULL
  AND NOT EXISTS (SELECT 1 FROM dbo.ProductAttributeValues o WHERE o.AttributeId = v.AttributeId AND o.Slug = d.Slug);
SET @n = @@ROWCOUNT;
IF @n > 0 PRINT N'  Giá trị đã có được gắn slug theo thiết kế: ' + CAST(@n AS nvarchar(10));

INSERT dbo.ProductAttributeValues (AttributeId, Value, DisplayOrder, Slug)
SELECT a.Id, d.Value, d.Ord, d.Slug
FROM #mg21_vals d JOIN dbo.ProductAttributes a ON a.Slug = d.AttrSlug
WHERE NOT EXISTS (SELECT 1 FROM dbo.ProductAttributeValues v WHERE v.AttributeId = a.Id AND v.Value = d.Value);
SET @n = @@ROWCOUNT;
INSERT #mg21_log (Step, Rows, Note) VALUES (N'ProductAttributeValues thêm mới', @n, NULL);
PRINT N'  ProductAttributeValues: thêm ' + CAST(@n AS nvarchar(10));

IF EXISTS (SELECT 1 FROM dbo.ProductAttributeValues v JOIN dbo.ProductAttributes a ON a.Id = v.AttributeId
           JOIN #mg21_vals d ON d.AttrSlug = a.Slug AND d.Value = v.Value WHERE ISNULL(v.Slug, '') <> d.Slug)
BEGIN
    PRINT N'  CẢNH BÁO: giá trị đã có mang slug khác thiết kế (giữ nguyên):';
    SELECT v.Id, Attribute = a.Slug, v.Value, v.Slug, DesignSlug = d.Slug
    FROM dbo.ProductAttributeValues v JOIN dbo.ProductAttributes a ON a.Id = v.AttributeId
    JOIN #mg21_vals d ON d.AttrSlug = a.Slug AND d.Value = v.Value WHERE ISNULL(v.Slug, '') <> d.Slug;
END

/* 3.6 Bộ thuộc tính theo nhóm (CategoryId = NULL) — chỉ thêm dòng thiếu, không ghi đè chỉnh sửa của admin */
INSERT dbo.CategoryAttributes (GroupId, CategoryId, AttributeId, Section, DisplayOrder, IsRequired, IsFilterable,
                               IsComparable, ShowOnCard, IsVariantOption, DisplayTemplate)
SELECT g.Id, NULL, a.Id, b.Section, b.Ord, b.Req, b.Flt, b.Cmp, b.Card, b.Var, b.Template
FROM #mg21_binds b
JOIN dbo.ProductGroups g ON g.Code = b.GroupCode
JOIN dbo.ProductAttributes a ON a.Slug = b.AttrSlug
WHERE NOT EXISTS (SELECT 1 FROM dbo.CategoryAttributes x WHERE x.GroupId = g.Id AND x.CategoryId IS NULL AND x.AttributeId = a.Id);
SET @n = @@ROWCOUNT;
INSERT #mg21_log (Step, Rows, Note) VALUES (N'CategoryAttributes thêm mới', @n, NULL);
PRINT N'  CategoryAttributes: thêm ' + CAST(@n AS nvarchar(10));
SELECT [Group] = g.Code, Bindings = COUNT(x.Id)
FROM dbo.ProductGroups g LEFT JOIN dbo.CategoryAttributes x ON x.GroupId = g.Id AND x.CategoryId IS NULL
GROUP BY g.Code, g.DisplayOrder ORDER BY g.DisplayOrder;
IF EXISTS (SELECT 1 FROM #mg21_binds b JOIN dbo.ProductGroups g ON g.Code = b.GroupCode JOIN dbo.ProductAttributes a ON a.Slug = b.AttrSlug
           JOIN dbo.CategoryAttributes x ON x.GroupId = g.Id AND x.CategoryId IS NULL AND x.AttributeId = a.Id
           WHERE x.DisplayOrder <> b.Ord OR x.IsRequired <> b.Req OR x.IsFilterable <> b.Flt OR x.IsComparable <> b.Cmp
              OR x.ShowOnCard <> b.Card OR x.IsVariantOption <> b.Var OR ISNULL(x.DisplayTemplate, N'') <> ISNULL(b.Template, N'')
              OR ISNULL(x.Section, N'') <> ISNULL(b.Section, N''))
    PRINT N'  Ghi chú: có dòng CategoryAttributes khác thiết kế (đã chỉnh trên admin?) — giữ nguyên.';
IF EXISTS (SELECT 1 FROM #mg21_binds b WHERE NOT EXISTS (SELECT 1 FROM dbo.ProductGroups g WHERE g.Code = b.GroupCode)
                                          OR NOT EXISTS (SELECT 1 FROM dbo.ProductAttributes a WHERE a.Slug = b.AttrSlug))
    THROW 52130, N'21: thiếu nhóm hoặc thuộc tính cho bộ thuộc tính theo nhóm — dừng, ROLLBACK.', 1;

/* 3.7 Slug cho giá trị cũ: chỉ ASCII (chữ, số, khoảng trắng, - . %) và không trùng trong thuộc tính */
DECLARE @cand TABLE (Id int PRIMARY KEY, AttributeId int, Slug varchar(120));
INSERT @cand (Id, AttributeId, Slug)
SELECT v.Id, v.AttributeId, CAST(s4.s AS varchar(120))
FROM dbo.ProductAttributeValues v
CROSS APPLY (SELECT s = LOWER(REPLACE(REPLACE(REPLACE(v.Value, N'%', N''), N'.', N'-'), N' ', N'-'))) s1
CROSS APPLY (SELECT s = REPLACE(REPLACE(REPLACE(REPLACE(s1.s, N'--', N'-'), N'--', N'-'), N'--', N'-'), N'--', N'-')) s2
CROSS APPLY (SELECT s = CASE WHEN LEFT(s2.s, 1) = N'-' THEN SUBSTRING(s2.s, 2, 200) ELSE s2.s END) s3
CROSS APPLY (SELECT s = CASE WHEN LEN(s3.s) > 0 AND RIGHT(s3.s, 1) = N'-' THEN LEFT(s3.s, LEN(s3.s) - 1) ELSE s3.s END) s4
WHERE v.Slug IS NULL
  AND v.Value COLLATE Latin1_General_BIN2 NOT LIKE N'%[^A-Za-z0-9 .%-]%'
  AND LEN(s4.s) BETWEEN 1 AND 120 AND s4.s NOT LIKE N'%--%';

DECLARE @nullSlug int = (SELECT COUNT(*) FROM dbo.ProductAttributeValues WHERE Slug IS NULL);
UPDATE v SET Slug = c.Slug
FROM dbo.ProductAttributeValues v
JOIN (SELECT Id, AttributeId, Slug, cnt = COUNT(*) OVER (PARTITION BY AttributeId, Slug) FROM @cand) c ON c.Id = v.Id
WHERE c.cnt = 1
  AND NOT EXISTS (SELECT 1 FROM dbo.ProductAttributeValues o WHERE o.AttributeId = c.AttributeId AND o.Slug = c.Slug);
SET @n = @@ROWCOUNT;
INSERT #mg21_log (Step, Rows, Note) VALUES (N'Slug giá trị cũ (ASCII)', @n,
    CONCAT(@nullSlug - @n, N' giá trị giữ Slug NULL (có dấu/ký tự lạ hoặc trùng) — API dùng Id làm khoá lọc'));
PRINT N'  Slug cho giá trị cũ: gắn ' + CAST(@n AS nvarchar(10)) + N', giữ NULL ' + CAST(@nullSlug - @n AS nvarchar(10));

EXEC sp_set_session_context N'mg21.step', 3;
GO

/* =====================================================================
   Bước 4 — sửa dữ liệu
   ===================================================================== */
IF @@TRANCOUNT <> 1 OR ISNULL(CAST(SESSION_CONTEXT(N'mg21.step') AS int), 0) <> 3
BEGIN
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    RAISERROR(N'21: bước trước chưa hoàn tất — đã ROLLBACK, dừng. DB không thay đổi.', 16, 1);
    SET NOEXEC ON;
END
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @n int;
PRINT N'';
PRINT N'--- BƯỚC 4: SỬA DỮ LIỆU ---';

/* 4.1 Mỗi biến thể một dòng tồn kho theo VariantId */
DECLARE @newInv TABLE (InventoryId int, ProductId int, VariantId int, CurrentStock int);
INSERT dbo.Inventories (ProductId, VariantId, CurrentStock, MinimumStock, ReorderPoint, AverageCost, LastPurchasePrice,
                        LastUpdated, Location, [Status])
OUTPUT inserted.Id, inserted.ProductId, inserted.VariantId, inserted.CurrentStock INTO @newInv
SELECT v.ProductId, v.Id, st.Qty, 5, 10, ISNULL(v.CostPrice, 0), 0, GETDATE(), pl.Location,
       CASE WHEN st.Qty <= 0 THEN 3 WHEN st.Qty <= 5 THEN 2 ELSE 1 END       -- OutOfStock / LowStock / InStock (StockLedger.ComputeStatus)
FROM dbo.ProductVariants v
CROSS APPLY (SELECT Qty = CASE WHEN v.StockQuantity > 0 THEN v.StockQuantity ELSE 0 END) st
OUTER APPLY (SELECT TOP 1 i.Location FROM dbo.Inventories i WHERE i.ProductId = v.ProductId AND i.VariantId IS NULL ORDER BY i.Id) pl
WHERE NOT EXISTS (SELECT 1 FROM dbo.Inventories i WHERE i.VariantId = v.Id)
ORDER BY v.Id;
SET @n = @@ROWCOUNT;
INSERT #mg21_log (Step, Rows, Note) VALUES (N'Inventories theo biến thể thêm mới', @n, N'CurrentStock = MAX(StockQuantity, 0)');
PRINT N'  Inventories theo biến thể: thêm ' + CAST(@n AS nvarchar(10));
IF @n > 0
    SELECT TOP (30) InventoryId, ProductId, VariantId, CurrentStock FROM @newInv ORDER BY VariantId;

/* 4.2 Lịch sử xuất bán: số âm */
DECLARE @flip TABLE (Id int PRIMARY KEY);
UPDATE dbo.InventoryHistories SET Quantity = -Quantity
OUTPUT inserted.Id INTO @flip
WHERE TransactionType = N'Sale' AND Quantity > 0;
SET @n = @@ROWCOUNT;
INSERT #mg21_log (Step, Rows, Note) VALUES (N'InventoryHistories Sale đổi sang số âm', @n, NULL);
PRINT N'  InventoryHistories ''Sale'' dương → âm: ' + CAST(@n AS nvarchar(10));
-- Cho rollback: ghi đúng các Id vừa đổi dấu (dạng khoảng "a-b,c", mỗi extended property <= ~7000 ký tự).
-- Dòng Sale đã âm từ trước (seed 18, script 19, API) KHÔNG nằm trong danh sách nên rollback không đụng tới.
IF @n > 0 AND EXISTS (SELECT 1 FROM sys.extended_properties WHERE major_id = OBJECT_ID(N'dbo.ProductGroups') AND minor_id = 0 AND name = N'ELS21_MaxVariantIdBefore')
BEGIN
    DECLARE @chunkBase int = ISNULL((SELECT MAX(TRY_CAST(SUBSTRING(name, 19, 10) AS int)) FROM sys.extended_properties
                                     WHERE major_id = OBJECT_ID(N'dbo.ProductGroups') AND minor_id = 0 AND name LIKE N'ELS21[_]SaleFlipped[_]%'), 0);
    DECLARE @chunks TABLE (Chunk int PRIMARY KEY, Ids varchar(max));
    ;WITH g AS (SELECT Id, grp = Id - ROW_NUMBER() OVER (ORDER BY Id) FROM @flip),
          r AS (SELECT lo = MIN(Id), hi = MAX(Id) FROM g GROUP BY grp),
          t AS (SELECT lo, tok = CAST(CASE WHEN lo = hi THEN CONCAT(lo, '') ELSE CONCAT(lo, '-', hi) END AS varchar(30)) FROM r),
          c AS (SELECT lo, tok, chunk = SUM(LEN(tok) + 1) OVER (ORDER BY lo ROWS UNBOUNDED PRECEDING) / 7000 FROM t)
    INSERT @chunks (Chunk, Ids)
    SELECT chunk, STRING_AGG(CAST(tok AS varchar(max)), ',') WITHIN GROUP (ORDER BY lo) FROM c GROUP BY chunk;
    DECLARE @ck int, @ids varchar(7500), @pname sysname, @prevCnt int;
    DECLARE ck_cur CURSOR LOCAL FAST_FORWARD FOR SELECT Chunk, CAST(Ids AS varchar(7500)) FROM @chunks ORDER BY Chunk;
    OPEN ck_cur;
    FETCH NEXT FROM ck_cur INTO @ck, @ids;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        SET @chunkBase += 1;
        SET @pname = N'ELS21_SaleFlipped_' + RIGHT(N'00' + CAST(@chunkBase AS nvarchar(10)), 3);
        EXEC sp_addextendedproperty @pname, @ids, N'SCHEMA', N'dbo', N'TABLE', N'ProductGroups';
        FETCH NEXT FROM ck_cur INTO @ck, @ids;
    END
    CLOSE ck_cur;
    DEALLOCATE ck_cur;
    SET @prevCnt = (SELECT CAST(value AS int) FROM sys.extended_properties WHERE major_id = OBJECT_ID(N'dbo.ProductGroups') AND minor_id = 0 AND name = N'ELS21_SaleFlippedCount');
    IF @prevCnt IS NULL
        EXEC sp_addextendedproperty N'ELS21_SaleFlippedCount', @n, N'SCHEMA', N'dbo', N'TABLE', N'ProductGroups';
    ELSE
    BEGIN
        SET @prevCnt += @n;
        EXEC sp_updateextendedproperty N'ELS21_SaleFlippedCount', @prevCnt, N'SCHEMA', N'dbo', N'TABLE', N'ProductGroups';
    END
    PRINT N'  Ghi danh sách Id đã đổi dấu vào extended property ELS21_SaleFlipped_* (cho rollback).';
END

/* 4.3 Snapshot tên sản phẩm trên dòng đơn cũ */
UPDATE oi SET ProductName = p.Name
FROM dbo.OrderItems oi JOIN dbo.Products p ON p.Id = oi.ProductId
WHERE oi.ProductName IS NULL;
SET @n = @@ROWCOUNT;
INSERT #mg21_log (Step, Rows, Note) VALUES (N'OrderItems.ProductName điền từ Products.Name', @n, NULL);
PRINT N'  OrderItems.ProductName điền từ Products.Name: ' + CAST(@n AS nvarchar(10));

EXEC sp_set_session_context N'mg21.step', 4;
GO

/* =====================================================================
   Bước 5 — kiểm tra sau, COMMIT (apply) hoặc ROLLBACK (dryrun)
   ===================================================================== */
IF @@TRANCOUNT <> 1 OR ISNULL(CAST(SESSION_CONTEXT(N'mg21.step') AS int), 0) <> 4
BEGIN
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    RAISERROR(N'21: bước trước chưa hoàn tất — đã ROLLBACK, dừng. DB không thay đổi.', 16, 1);
    SET NOEXEC ON;
END
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @Mode nvarchar(10) = (SELECT Mode FROM #mg21_ctx);
PRINT N'';
PRINT N'--- SỐ LIỆU SAU (trong transaction) ---';
EXEC #mg21_report N'SAU';

PRINT N'';
PRINT N'--- TÓM TẮT THAY ĐỔI ---';
SELECT Step, Rows, Note FROM #mg21_log ORDER BY Seq;

-- Hậu kiểm: sai → THROW (XACT_ABORT ROLLBACK toàn bộ)
EXEC #mg21_ddl_state;
IF EXISTS (SELECT 1 FROM #mg21_ddl WHERE Present = 0)
BEGIN
    SELECT Seq, Kind, [Table] = Tbl, Name FROM #mg21_ddl WHERE Present = 0;
    THROW 52150, N'21: hậu kiểm — thiếu đối tượng schema (xem trên). ROLLBACK.', 1;
END
IF EXISTS (SELECT 1 FROM #mg21_ddl WHERE Kind = 'COLUMN' AND Actual <> Spec)
    THROW 52151, N'21: hậu kiểm — cột sai kiểu. ROLLBACK.', 1;
IF (SELECT COUNT(*) FROM dbo.ProductGroups g JOIN #mg21_groups d ON d.Code = g.Code) <> 5
    THROW 52152, N'21: hậu kiểm — thiếu nhóm hàng. ROLLBACK.', 1;
IF EXISTS (SELECT 1 FROM dbo.Categories WHERE GroupId IS NULL)
    THROW 52153, N'21: hậu kiểm — còn danh mục GroupId NULL. ROLLBACK.', 1;
IF EXISTS (SELECT 1 FROM dbo.ProductVariants v WHERE NOT EXISTS (SELECT 1 FROM dbo.Inventories i WHERE i.VariantId = v.Id))
    THROW 52154, N'21: hậu kiểm — có biến thể chưa có dòng tồn kho. ROLLBACK.', 1;
IF EXISTS (SELECT 1 FROM dbo.InventoryHistories WHERE TransactionType = N'Sale' AND Quantity > 0)
    THROW 52155, N'21: hậu kiểm — còn lịch sử Sale số dương. ROLLBACK.', 1;
IF EXISTS (SELECT 1 FROM #mg21_snap b JOIN #mg21_snap a ON b.Phase = N'TRƯỚC' AND a.Phase = N'SAU'
           WHERE b.Products <> a.Products OR b.Laptops <> a.Laptops OR b.LaptopCategories <> a.LaptopCategories
              OR ISNULL(b.FpLaptops, 0) <> ISNULL(a.FpLaptops, 0) OR b.ShaLaptops <> a.ShaLaptops
              OR ISNULL(b.FpAllProducts, 0) <> ISNULL(a.FpAllProducts, 0)
              OR ISNULL(b.FpLaptopCategories, 0) <> ISNULL(a.FpLaptopCategories, 0) OR b.ShaLaptopCategories <> a.ShaLaptopCategories
              OR b.Orders <> a.Orders OR b.OrderItems <> a.OrderItems OR b.Variants <> a.Variants)
    THROW 52156, N'21: hậu kiểm — dữ liệu laptop (sản phẩm/danh mục/đơn) khác trước khi chạy. ROLLBACK.', 1;
PRINT N'Hậu kiểm: OK (schema đủ, 5 nhóm, danh mục đã có nhóm, mỗi biến thể có tồn kho, dữ liệu laptop không đổi).';

IF @Mode = N'apply'
BEGIN
    COMMIT TRANSACTION;
    EXEC sp_set_session_context N'mg21.step', 5;
    PRINT N'';
    PRINT N'APPLY: đã COMMIT. Tiếp theo (chỉ môi trường Development): 22_seed_gear_demo.sql; sau đó deploy API mới.';
END
ELSE
BEGIN
    ROLLBACK TRANSACTION;
    EXEC sp_set_session_context N'mg21.step', 5;
    PRINT N'';
    PRINT N'DRY-RUN: đã ROLLBACK. Kiểm tra lại DB sau rollback:';
    EXEC #mg21_report N'SAU ROLLBACK';
    EXEC #mg21_ddl_state;
    IF (SELECT COUNT(*) FROM #mg21_ddl WHERE Present = 1) <> (SELECT PresentBefore FROM #mg21_ctx)
        THROW 52160, N'21: DRY-RUN — số đối tượng schema sau ROLLBACK khác trước khi chạy!', 1;
    IF EXISTS (SELECT 1 FROM #mg21_snap b JOIN #mg21_snap a ON b.Phase = N'TRƯỚC' AND a.Phase = N'SAU ROLLBACK'
               WHERE b.Products <> a.Products OR b.Categories <> a.Categories OR b.Inventories <> a.Inventories
                  OR b.Attributes <> a.Attributes OR b.AttributeValues <> a.AttributeValues
                  OR ISNULL(b.Groups, -1) <> ISNULL(a.Groups, -1) OR ISNULL(b.GroupAttributes, -1) <> ISNULL(a.GroupAttributes, -1)
                  OR ISNULL(b.VariantInventories, -1) <> ISNULL(a.VariantInventories, -1)
                  OR ISNULL(b.FpAllProducts, 0) <> ISNULL(a.FpAllProducts, 0) OR b.ShaLaptops <> a.ShaLaptops
                  OR b.ShaLaptopCategories <> a.ShaLaptopCategories)
        THROW 52161, N'21: DRY-RUN — dữ liệu sau ROLLBACK khác trước khi chạy!', 1;
    PRINT N'DRY-RUN: DB giống hệt trước khi chạy (số dòng, fingerprint, schema). Chạy lại với -v Mode=apply để áp dụng.';
END
GO
