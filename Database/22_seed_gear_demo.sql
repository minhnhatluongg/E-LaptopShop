:on error exit
/* =====================================================================
   22_seed_gear_demo.sql — dữ liệu DEMO cho 4 nhóm mới (4 PC, 4 ghế, 4 chuột, 4 bàn phím)
   CHỈ cho Development/test. Hợp đồng: docs/09_MULTI_GROUP_CATALOG_DESIGN.md mục 4.
   Nguồn: fe-LaptopShop/app/docs/claude/gear-demo.json (giá: price = giá bán cuối, original = giá niêm yết, VND)
   Ảnh: E-LaptopShop/wwwroot/images/market/<demo-slug>.webp (URL tương đối /images/market/..., FE tự ghép
   VITE_API_BASE_URL). Không tự chạy khi API khởi động.
   ---------------------------------------------------------------------
   Mỗi dòng demo → 1 sản phẩm (slug sinh từ tên) thuộc danh mục gốc của nhóm (21 tạo), thương hiệu demo
   "E-LaptopShop Gear" (slug elaptopshop-gear), IsActive = 1:
     - Products.Price = original (niêm yết), Discount = ROUND(100 × (1 − price/original), 2) (chỉ để màn cũ hiển thị),
       InStock = tồn thử nghiệm.
     - 1 ProductVariants mặc định: SKU = 'DEMO-' + UPPER(demo slug), Price = price (giá bán cuối, đúng JSON),
       CompareAtPrice = original (NULL nếu bằng price), Name = N'Tiêu chuẩn', IsDefault = 1, IsActive = 1,
       ImageId = ảnh chính, StockQuantity = tồn thử nghiệm.
     - 1 Inventories theo VariantId (tồn: PC 8, ghế 12, chuột 40, bàn phím 25) + 1 InventoryHistories mở sổ
       (TransactionType 'Adjustment', số dương, ReferenceType 'Manual').
     - 1 ProductImages IsMain = 1, ImageUrl '/images/market/<demo-slug>.webp'.
     - ProductSpecValues theo bảng mục 4 (Option/MultiOption → AttributeValueId, Number → NumberValue,
       Boolean → BoolValue). Không bịa thông số JSON không có. Giá trị Option chưa có (CPU/GPU mẫu, màu ghế)
       được thêm vào danh sách giá trị của thuộc tính kèm slug. Không ghi ProductSpecifications (mục 4 không yêu cầu).
   Khoá tự nhiên: thương hiệu theo slug, sản phẩm theo slug, biến thể theo SKU. Chạy lại → 0 dòng thêm.
   Xung đột (slug sản phẩm đã có nhưng không phải của seed — khác thương hiệu hoặc không có biến thể SKU DEMO-
   tương ứng; hoặc SKU DEMO- đang thuộc sản phẩm khác; hoặc slug giá trị thuộc tính đã dùng) → báo, bỏ qua,
   KHÔNG ghi đè. Tất cả trong MỘT transaction; cuối cùng kiểm tra đúng 16 SKU DEMO-, không trùng.

   CÁCH CHẠY (bắt buộc -v Env=Development; cần 21_catalog_multigroup.sql đã apply):
     sqlcmd -S "(localdb)\MSSQLLocalDB" -d <db> -E -f 65001 -I -b -v Env=Development -i .\Database\22_seed_gear_demo.sql
   Thiếu -v Env: sqlcmd báo "'Env' scripting variable not defined", exit 1, không gửi lệnh nào.
   Env khác Development → THROW, chưa thay đổi gì. Đừng đặt biến môi trường tên Env.
   Exit code: 0 = đủ 16 SKU demo; 1 = bị chặn/lỗi (DB không đổi) hoặc còn thiếu SKU do xung đột (phần không xung
   đột đã ghi — xem báo cáo).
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

EXEC sp_set_session_context N'seed22.step', 0;

DECLARE @Env nvarchar(50) = LTRIM(RTRIM(N'$(Env)'));
IF @Env COLLATE Latin1_General_CI_AS <> N'Development'
    THROW 52300, N'22: chỉ chạy cho môi trường Development — cần -v Env=Development. Chưa thay đổi gì.', 1;
IF @@TRANCOUNT > 0
    THROW 52301, N'22: phiên đang có transaction mở. Chạy script trong một phiên mới.', 1;

PRINT N'======================================================================';
PRINT N' 22_seed_gear_demo — Env: ' + @Env;
PRINT N' Server  : ' + ISNULL(CAST(@@SERVERNAME AS nvarchar(128)), N'?');
PRINT N' Database: ' + DB_NAME();
PRINT N' Lúc (UTC): ' + CONVERT(nvarchar(30), SYSUTCDATETIME(), 120);
PRINT N'======================================================================';

IF OBJECT_ID(N'dbo.Products', N'U') IS NULL OR OBJECT_ID(N'dbo.Brands', N'U') IS NULL OR OBJECT_ID(N'dbo.Categories', N'U') IS NULL
    THROW 52302, N'22: database này không có dbo.Products / dbo.Brands / dbo.Categories — sai đích (-d)? Dừng.', 1;

DECLARE @miss nvarchar(max) = (
    SELECT STRING_AGG(x.n, N', ') FROM (VALUES
        (N'bảng ProductGroups',             CASE WHEN OBJECT_ID(N'dbo.ProductGroups', N'U') IS NULL THEN 1 ELSE 0 END),
        (N'bảng CategoryAttributes',        CASE WHEN OBJECT_ID(N'dbo.CategoryAttributes', N'U') IS NULL THEN 1 ELSE 0 END),
        (N'bảng ProductSpecValues',         CASE WHEN OBJECT_ID(N'dbo.ProductSpecValues', N'U') IS NULL THEN 1 ELSE 0 END),
        (N'Categories.GroupId',             CASE WHEN COL_LENGTH(N'dbo.Categories', N'GroupId') IS NULL THEN 1 ELSE 0 END),
        (N'ProductAttributes.DataType',     CASE WHEN COL_LENGTH(N'dbo.ProductAttributes', N'DataType') IS NULL THEN 1 ELSE 0 END),
        (N'ProductAttributeValues.Slug',    CASE WHEN COL_LENGTH(N'dbo.ProductAttributeValues', N'Slug') IS NULL THEN 1 ELSE 0 END),
        (N'ProductVariants.IsDefault',      CASE WHEN COL_LENGTH(N'dbo.ProductVariants', N'IsDefault') IS NULL THEN 1 ELSE 0 END),
        (N'ProductVariants.Name',           CASE WHEN COL_LENGTH(N'dbo.ProductVariants', N'Name') IS NULL THEN 1 ELSE 0 END),
        (N'ProductVariants.ImageId',        CASE WHEN COL_LENGTH(N'dbo.ProductVariants', N'ImageId') IS NULL THEN 1 ELSE 0 END),
        (N'Inventories.VariantId',          CASE WHEN COL_LENGTH(N'dbo.Inventories', N'VariantId') IS NULL THEN 1 ELSE 0 END)) x(n, m)
    WHERE x.m = 1);
IF @miss IS NOT NULL
BEGIN
    DECLARE @mm nvarchar(max) = N'22: thiếu ' + @miss + N' — chạy 21_catalog_multigroup.sql (Mode=apply) trước. Dừng, chưa thay đổi gì.';
    THROW 52303, @mm, 1;
END

EXEC sp_set_session_context N'seed22.step', 1;
GO

IF @@TRANCOUNT <> 0 OR ISNULL(CAST(SESSION_CONTEXT(N'seed22.step') AS int), 0) <> 1
BEGIN
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    RAISERROR(N'22: bước trước chưa hoàn tất — dừng. DB không thay đổi.', 16, 1);
    SET NOEXEC ON;
END
SET NOCOUNT ON;
SET XACT_ABORT ON;

/* ---------------------------------------------------------------------
   Dữ liệu nguồn (gear-demo.json, giữ nguyên số)
   --------------------------------------------------------------------- */
DECLARE @demo TABLE (
    Ord int NOT NULL PRIMARY KEY, DemoSlug varchar(40) NOT NULL, GroupCode varchar(50) NOT NULL,
    Name nvarchar(150) NOT NULL, ProductSlug varchar(200) NOT NULL, Specs nvarchar(300) NOT NULL,
    Price decimal(18,2) NOT NULL, Original decimal(18,2) NOT NULL, FileSize bigint NOT NULL,
    Sku AS CAST('DEMO-' + UPPER(DemoSlug) AS nvarchar(100)),
    ImageUrl AS CAST(N'/images/market/' + DemoSlug + N'.webp' AS nvarchar(255)));
INSERT @demo (Ord, DemoSlug, GroupCode, Name, ProductSlug, Specs, Price, Original, FileSize) VALUES
 ( 1, 'pc-1',         'pc',         N'PC Gaming Nova G5 RGB',      'pc-gaming-nova-g5-rgb',      N'Core i5-12400F · RTX 4060 · RAM 16GB · SSD 512GB',       14990000, 17990000, 22376),
 ( 2, 'pc-2',         'pc',         N'PC Gaming Frost White',      'pc-gaming-frost-white',      N'Ryzen 5 7500F · RTX 4060 Ti · RAM 32GB · SSD 1TB',       20990000, 23990000, 24268),
 ( 3, 'pc-3',         'pc',         N'PC Gaming Ember Mini',       'pc-gaming-ember-mini',       N'Ryzen 5 5600 · RX 6600 · RAM 16GB · SSD 512GB',          11990000, 13990000, 20398),
 ( 4, 'pc-4',         'pc',         N'PC Gaming Aurora Pro',       'pc-gaming-aurora-pro',       N'Core i7-14700F · RTX 4070 · RAM 32GB · SSD 1TB',         32990000, 37490000, 24950),
 ( 5, 'ghe-gaming-1', 'ghe-gaming', N'Ghế gaming Racer R1',        'ghe-gaming-racer-r1',        N'Da PU đen đỏ · Ngả 150° · Tải trọng 120kg',              1990000,  2490000,  14874),
 ( 6, 'ghe-gaming-2', 'ghe-gaming', N'Ghế gaming Cloud Ivory',     'ghe-gaming-cloud-ivory',     N'Da PU màu kem · Gối tựa cổ · Tải trọng 130kg',           2790000,  3390000,  13696),
 ( 7, 'ghe-gaming-3', 'ghe-gaming', N'Ghế công thái học Air Mesh', 'ghe-cong-thai-hoc-air-mesh', N'Lưng lưới · Tay vịn 3D · Tải trọng 120kg',               3190000,  3990000,  15570),
 ( 8, 'ghe-gaming-4', 'ghe-gaming', N'Ghế gaming Blossom Pink',    'ghe-gaming-blossom-pink',    N'Da PU hồng trắng · Ngả 155° · Tải trọng 110kg',          2290000,  2890000,  10998),
 ( 9, 'chuot-1',      'chuot',      N'Chuột gaming Pulse RGB',     'chuot-gaming-pulse-rgb',     N'6 nút · 12.000 DPI · Không dây 2.4GHz',                  490000,   690000,   8744),
 (10, 'chuot-2',      'chuot',      N'Chuột gaming Air Lite',      'chuot-gaming-air-lite',      N'58g · 16.000 DPI · Không dây 2.4GHz',                    790000,   990000,   8094),
 (11, 'chuot-3',      'chuot',      N'Chuột không dây Ergo Pro',   'chuot-khong-day-ergo-pro',   N'Cuộn ngang · 8.000 DPI · Bluetooth',                     990000,   1290000,  9016),
 (12, 'chuot-4',      'chuot',      N'Chuột không dây Mellow',     'chuot-khong-day-mellow',     N'Silent click · 1.600 DPI · Bluetooth',                   249000,   349000,   7178),
 (13, 'ban-phim-1',   'ban-phim',   N'Bàn phím cơ Spectrum 104',   'ban-phim-co-spectrum-104',   N'Full size · Red switch · LED RGB · USB',                 690000,   890000,   18562),
 (14, 'ban-phim-2',   'ban-phim',   N'Bàn phím cơ Ice Blue 75',    'ban-phim-co-ice-blue-75',    N'Layout 75% · Hot swap · Bluetooth · USB-C',              1190000,  1490000,  13894),
 (15, 'ban-phim-3',   'ban-phim',   N'Bàn phím cơ Carbon 68',      'ban-phim-co-carbon-68',      N'68 phím · Yellow switch · USB-C',                        890000,   1190000,  14884),
 (16, 'ban-phim-4',   'ban-phim',   N'Bàn phím cơ Matcha 82',      'ban-phim-co-matcha-82',      N'Núm xoay · Linear switch · Không dây 2.4GHz',            1390000,  1690000,  14402);

DECLARE @stock TABLE (GroupCode varchar(50) NOT NULL PRIMARY KEY, Qty int NOT NULL, RootSlug varchar(200) NOT NULL);
INSERT @stock VALUES ('pc', 8, 'pc-gaming'), ('ghe-gaming', 12, 'ghe-gaming'), ('chuot', 40, 'chuot-may-tinh'), ('ban-phim', 25, 'ban-phim');

-- Thông số theo mục 4. Kind: O = Option/MultiOption (ValueText + ValueSlug), N = Number, B = Boolean
DECLARE @spec TABLE (DemoSlug varchar(40) NOT NULL, AttrSlug varchar(80) NOT NULL, Kind char(1) NOT NULL,
    ValueText nvarchar(100) NULL, ValueSlug varchar(120) NULL, Num decimal(18,4) NULL, Bool bit NULL,
    AttributeId int NULL, AttributeValueId int NULL);
INSERT @spec (DemoSlug, AttrSlug, Kind, ValueText, ValueSlug, Num, Bool) VALUES
 ('pc-1', 'cpu', 'O', N'Core i5-12400F', 'core-i5-12400f', NULL, NULL), ('pc-1', 'gpu', 'O', N'RTX 4060', 'rtx-4060', NULL, NULL),
 ('pc-1', 'ram', 'O', N'16GB', '16gb', NULL, NULL),                     ('pc-1', 'ssd', 'O', N'512GB', '512gb', NULL, NULL),
 ('pc-2', 'cpu', 'O', N'Ryzen 5 7500F', 'ryzen-5-7500f', NULL, NULL),   ('pc-2', 'gpu', 'O', N'RTX 4060 Ti', 'rtx-4060-ti', NULL, NULL),
 ('pc-2', 'ram', 'O', N'32GB', '32gb', NULL, NULL),                     ('pc-2', 'ssd', 'O', N'1TB', '1tb', NULL, NULL),
 ('pc-3', 'cpu', 'O', N'Ryzen 5 5600', 'ryzen-5-5600', NULL, NULL),     ('pc-3', 'gpu', 'O', N'RX 6600', 'rx-6600', NULL, NULL),
 ('pc-3', 'ram', 'O', N'16GB', '16gb', NULL, NULL),                     ('pc-3', 'ssd', 'O', N'512GB', '512gb', NULL, NULL),
 ('pc-4', 'cpu', 'O', N'Core i7-14700F', 'core-i7-14700f', NULL, NULL), ('pc-4', 'gpu', 'O', N'RTX 4070', 'rtx-4070', NULL, NULL),
 ('pc-4', 'ram', 'O', N'32GB', '32gb', NULL, NULL),                     ('pc-4', 'ssd', 'O', N'1TB', '1tb', NULL, NULL),
 ('ghe-gaming-1', 'chat-lieu', 'O', N'Da PU', 'da-pu', NULL, NULL),      ('ghe-gaming-1', 'color', 'O', N'Đen đỏ', 'den-do', NULL, NULL),
 ('ghe-gaming-1', 'goc-nga', 'N', NULL, NULL, 150, NULL),                ('ghe-gaming-1', 'tai-trong', 'N', NULL, NULL, 120, NULL),
 ('ghe-gaming-2', 'chat-lieu', 'O', N'Da PU', 'da-pu', NULL, NULL),      ('ghe-gaming-2', 'color', 'O', N'Kem', 'kem', NULL, NULL),
 ('ghe-gaming-2', 'goi-tua-co', 'B', NULL, NULL, NULL, 1),               ('ghe-gaming-2', 'tai-trong', 'N', NULL, NULL, 130, NULL),
 ('ghe-gaming-3', 'chat-lieu', 'O', N'Lưới', 'luoi', NULL, NULL),        ('ghe-gaming-3', 'tay-vin', 'O', N'3D', '3d', NULL, NULL),
 ('ghe-gaming-3', 'tai-trong', 'N', NULL, NULL, 120, NULL),
 ('ghe-gaming-4', 'chat-lieu', 'O', N'Da PU', 'da-pu', NULL, NULL),      ('ghe-gaming-4', 'color', 'O', N'Hồng trắng', 'hong-trang', NULL, NULL),
 ('ghe-gaming-4', 'goc-nga', 'N', NULL, NULL, 155, NULL),                ('ghe-gaming-4', 'tai-trong', 'N', NULL, NULL, 110, NULL),
 ('chuot-1', 'so-nut', 'N', NULL, NULL, 6, NULL),                        ('chuot-1', 'dpi', 'N', NULL, NULL, 12000, NULL),
 ('chuot-1', 'ket-noi', 'O', N'Không dây 2.4GHz', 'khong-day-2-4ghz', NULL, NULL),
 ('chuot-2', 'khoi-luong-g', 'N', NULL, NULL, 58, NULL),                 ('chuot-2', 'dpi', 'N', NULL, NULL, 16000, NULL),
 ('chuot-2', 'ket-noi', 'O', N'Không dây 2.4GHz', 'khong-day-2-4ghz', NULL, NULL),
 ('chuot-3', 'tinh-nang', 'O', N'Cuộn ngang', 'cuon-ngang', NULL, NULL), ('chuot-3', 'dpi', 'N', NULL, NULL, 8000, NULL),
 ('chuot-3', 'ket-noi', 'O', N'Bluetooth', 'bluetooth', NULL, NULL),
 ('chuot-4', 'tinh-nang', 'O', N'Silent click', 'silent-click', NULL, NULL), ('chuot-4', 'dpi', 'N', NULL, NULL, 1600, NULL),
 ('chuot-4', 'ket-noi', 'O', N'Bluetooth', 'bluetooth', NULL, NULL),
 ('ban-phim-1', 'layout', 'O', N'Full size', 'full-size', NULL, NULL),   ('ban-phim-1', 'switch', 'O', N'Red', 'red', NULL, NULL),
 ('ban-phim-1', 'led', 'O', N'RGB', 'rgb', NULL, NULL),                  ('ban-phim-1', 'ket-noi', 'O', N'USB', 'usb', NULL, NULL),
 ('ban-phim-2', 'layout', 'O', N'75%', '75', NULL, NULL),                ('ban-phim-2', 'hot-swap', 'B', NULL, NULL, NULL, 1),
 ('ban-phim-2', 'ket-noi', 'O', N'Bluetooth', 'bluetooth', NULL, NULL),  ('ban-phim-2', 'ket-noi', 'O', N'USB-C', 'usb-c', NULL, NULL),
 ('ban-phim-3', 'layout', 'O', N'68 phím', '68-phim', NULL, NULL),       ('ban-phim-3', 'switch', 'O', N'Yellow', 'yellow', NULL, NULL),
 ('ban-phim-3', 'ket-noi', 'O', N'USB-C', 'usb-c', NULL, NULL),
 ('ban-phim-4', 'tinh-nang', 'O', N'Núm xoay', 'num-xoay', NULL, NULL),  ('ban-phim-4', 'switch', 'O', N'Linear', 'linear', NULL, NULL),
 ('ban-phim-4', 'ket-noi', 'O', N'Không dây 2.4GHz', 'khong-day-2-4ghz', NULL, NULL);

/* ---------------------------------------------------------------------
   Kiểm tra 21 đã áp dụng: 5 nhóm, 4 danh mục gốc, thuộc tính đúng kiểu
   --------------------------------------------------------------------- */
DECLARE @msg nvarchar(max);
SET @msg = (SELECT STRING_AGG(c.Code, ', ') FROM (VALUES ('laptop'), ('pc'), ('ghe-gaming'), ('chuot'), ('ban-phim')) c(Code)
            WHERE NOT EXISTS (SELECT 1 FROM dbo.ProductGroups g WHERE g.Code = c.Code));
IF @msg IS NOT NULL
BEGIN
    SET @msg = N'22: thiếu nhóm hàng ' + @msg + N' — chạy 21_catalog_multigroup.sql (Mode=apply) trước. Dừng, chưa thay đổi gì.';
    THROW 52310, @msg, 1;
END

DECLARE @roots TABLE (GroupCode varchar(50) NOT NULL PRIMARY KEY, GroupId int NULL, CategoryId int NULL, Qty int NOT NULL);
INSERT @roots (GroupCode, GroupId, CategoryId, Qty)
SELECT s.GroupCode, g.Id,
       (SELECT TOP 1 c.Id FROM dbo.Categories c WHERE c.Slug = s.RootSlug AND c.GroupId = g.Id AND c.ParentId IS NULL AND c.IsDeleted = 0 ORDER BY c.Id),
       s.Qty
FROM @stock s LEFT JOIN dbo.ProductGroups g ON g.Code = s.GroupCode;
SET @msg = (SELECT STRING_AGG(r.GroupCode + '/' + s.RootSlug, ', ') FROM @roots r JOIN @stock s ON s.GroupCode = r.GroupCode WHERE r.CategoryId IS NULL);
IF @msg IS NOT NULL
BEGIN
    SET @msg = N'22: thiếu danh mục gốc (nhóm/slug) ' + @msg + N' — 21 chưa áp dụng hoặc slug bị xung đột. Dừng, chưa thay đổi gì.';
    THROW 52311, @msg, 1;
END

UPDATE s SET AttributeId = a.Id
FROM @spec s JOIN dbo.ProductAttributes a ON a.Slug = s.AttrSlug
WHERE (s.Kind = 'O' AND a.DataType IN ('Option', 'MultiOption'))
   OR (s.Kind = 'N' AND a.DataType = 'Number')
   OR (s.Kind = 'B' AND a.DataType = 'Boolean');
SET @msg = (SELECT STRING_AGG(x.AttrSlug, ', ') FROM (SELECT DISTINCT AttrSlug FROM @spec WHERE AttributeId IS NULL) x);
IF @msg IS NOT NULL
BEGIN
    SET @msg = N'22: thiếu thuộc tính hoặc sai DataType: ' + @msg + N' — 21 chưa áp dụng đủ. Dừng, chưa thay đổi gì.';
    THROW 52312, @msg, 1;
END

/* ---------------------------------------------------------------------
   Kế hoạch: sản phẩm nào thêm, nào đã có (của seed), nào xung đột
   --------------------------------------------------------------------- */
DECLARE @BrandSlug varchar(200) = 'elaptopshop-gear';
DECLARE @BrandId int = (SELECT TOP 1 Id FROM dbo.Brands WHERE Slug = @BrandSlug ORDER BY Id);

DECLARE @plan TABLE (Ord int PRIMARY KEY, DemoSlug varchar(40), Sku nvarchar(100), ProductSlug varchar(200),
    ExistingProductId int NULL, ExistingBrandId int NULL, SkuVariantId int NULL, SkuProductId int NULL,
    Status nvarchar(20) NULL, Detail nvarchar(400) NULL, ProductId int NULL, VariantId int NULL, ImageId int NULL, InventoryId int NULL);
INSERT @plan (Ord, DemoSlug, Sku, ProductSlug, ExistingProductId, ExistingBrandId, SkuVariantId, SkuProductId)
SELECT d.Ord, d.DemoSlug, d.Sku, d.ProductSlug, p.Id, p.BrandId, v.Id, v.ProductId
FROM @demo d
OUTER APPLY (SELECT TOP 1 x.Id, x.BrandId FROM dbo.Products x WHERE x.Slug = d.ProductSlug ORDER BY x.Id) p
OUTER APPLY (SELECT TOP 1 x.Id, x.ProductId FROM dbo.ProductVariants x WHERE x.SKU = d.Sku ORDER BY x.Id) v;
UPDATE @plan SET
    Status = CASE
        WHEN SkuVariantId IS NOT NULL AND SkuProductId = ExistingProductId AND ExistingBrandId = @BrandId THEN N'đã có'
        WHEN ExistingProductId IS NULL AND SkuVariantId IS NULL THEN N'thêm mới'
        ELSE N'XUNG ĐỘT' END,
    Detail = CASE
        WHEN SkuVariantId IS NOT NULL AND SkuProductId = ExistingProductId AND ExistingBrandId = @BrandId THEN NULL
        WHEN ExistingProductId IS NULL AND SkuVariantId IS NULL THEN NULL
        WHEN ExistingProductId IS NOT NULL AND SkuVariantId IS NULL
             THEN CONCAT(N'slug đã thuộc sản phẩm Id ', ExistingProductId, N' (BrandId ', ISNULL(CAST(ExistingBrandId AS nvarchar(10)), N'NULL'), N') không có biến thể ', Sku)
        WHEN ExistingProductId IS NULL
             THEN CONCAT(N'SKU ', Sku, N' đã thuộc biến thể Id ', SkuVariantId, N' của sản phẩm Id ', SkuProductId, N' (slug khác)')
        WHEN SkuProductId <> ExistingProductId
             THEN CONCAT(N'slug thuộc sản phẩm Id ', ExistingProductId, N', SKU thuộc sản phẩm Id ', SkuProductId)
        ELSE CONCAT(N'sản phẩm Id ', ExistingProductId, N' có SKU ', Sku, N' nhưng thương hiệu ', ISNULL(CAST(ExistingBrandId AS nvarchar(10)), N'NULL'),
                    N' khác thương hiệu demo ', ISNULL(CAST(@BrandId AS nvarchar(10)), N'(chưa có)')) END;

-- Giá trị Option cần có: khớp theo (thuộc tính, Value); chưa có → thêm với slug (nếu slug còn trống)
DECLARE @needVals TABLE (AttributeId int, AttrSlug varchar(80), ValueText nvarchar(100), ValueSlug varchar(120), ExistingId int NULL,
    SlugTakenBy int NULL, NewId int NULL, PRIMARY KEY (AttributeId, ValueText));
INSERT @needVals (AttributeId, AttrSlug, ValueText, ValueSlug)
SELECT DISTINCT s.AttributeId, s.AttrSlug, s.ValueText, s.ValueSlug
FROM @spec s JOIN @plan p ON p.DemoSlug = s.DemoSlug AND p.Status = N'thêm mới'
WHERE s.Kind = 'O';
UPDATE n SET ExistingId = (SELECT TOP 1 v.Id FROM dbo.ProductAttributeValues v WHERE v.AttributeId = n.AttributeId AND v.Value = n.ValueText ORDER BY v.Id)
FROM @needVals n;
UPDATE n SET SlugTakenBy = (SELECT TOP 1 v.Id FROM dbo.ProductAttributeValues v WHERE v.AttributeId = n.AttributeId AND v.Slug = n.ValueSlug ORDER BY v.Id)
FROM @needVals n WHERE n.ExistingId IS NULL;

DECLARE @before TABLE (Item nvarchar(60), N int);
INSERT @before VALUES
 (N'Brands (elaptopshop-gear)', (SELECT COUNT(*) FROM dbo.Brands WHERE Slug = @BrandSlug)),
 (N'Products (tổng)',           (SELECT COUNT(*) FROM dbo.Products)),
 (N'Products demo',             (SELECT COUNT(*) FROM dbo.Products p JOIN @demo d ON d.ProductSlug = p.Slug)),
 (N'ProductVariants DEMO-%',    (SELECT COUNT(*) FROM dbo.ProductVariants WHERE SKU LIKE 'DEMO-%')),
 (N'Inventories demo',          (SELECT COUNT(*) FROM dbo.Inventories i JOIN dbo.ProductVariants v ON v.Id = i.VariantId WHERE v.SKU LIKE 'DEMO-%')),
 (N'ProductImages demo',        (SELECT COUNT(*) FROM dbo.ProductImages i JOIN dbo.Products p ON p.Id = i.ProductId JOIN @demo d ON d.ProductSlug = p.Slug)),
 (N'ProductSpecValues demo',    (SELECT COUNT(*) FROM dbo.ProductSpecValues s JOIN dbo.Products p ON p.Id = s.ProductId JOIN @demo d ON d.ProductSlug = p.Slug)),
 (N'ProductAttributeValues',    (SELECT COUNT(*) FROM dbo.ProductAttributeValues));

PRINT N'';
PRINT N'--- KẾ HOẠCH ---';
SELECT p.Ord, p.DemoSlug, p.Sku, p.ProductSlug, p.Status, p.Detail FROM @plan p ORDER BY p.Ord;
IF EXISTS (SELECT 1 FROM @needVals WHERE ExistingId IS NULL)
    SELECT Attribute = AttrSlug, Value = ValueText, Slug = ValueSlug,
           Action = CASE WHEN SlugTakenBy IS NULL THEN N'thêm giá trị' ELSE CONCAT(N'XUNG ĐỘT slug (giá trị Id ', SlugTakenBy, N') — bỏ thông số') END
    FROM @needVals WHERE ExistingId IS NULL ORDER BY AttrSlug, ValueText;

/* ---------------------------------------------------------------------
   Ghi (một transaction)
   --------------------------------------------------------------------- */
DECLARE @ins TABLE (Item nvarchar(60) PRIMARY KEY, N int);
DECLARE @now datetime2 = SYSUTCDATETIME();
BEGIN TRANSACTION;

-- Thương hiệu
IF @BrandId IS NULL AND EXISTS (SELECT 1 FROM @plan WHERE Status = N'thêm mới')
BEGIN
    INSERT dbo.Brands (Name, Description, Slug, IsActive, CreatedAt)
    VALUES (N'E-LaptopShop Gear', N'Thương hiệu demo cho dữ liệu thử nghiệm (22_seed_gear_demo.sql) — chỉ dùng ở Development.', @BrandSlug, 1, GETUTCDATE());
    SET @BrandId = SCOPE_IDENTITY();
    INSERT @ins VALUES (N'Brands', 1);
END
ELSE INSERT @ins VALUES (N'Brands', 0);

-- Giá trị thuộc tính mới
DECLARE @newVals TABLE (Id int, AttributeId int, Value nvarchar(100));
INSERT dbo.ProductAttributeValues (AttributeId, Value, DisplayOrder, Slug)
OUTPUT inserted.Id, inserted.AttributeId, inserted.Value INTO @newVals
SELECT n.AttributeId, n.ValueText,
       ISNULL((SELECT MAX(v.DisplayOrder) FROM dbo.ProductAttributeValues v WHERE v.AttributeId = n.AttributeId), 0)
         + ROW_NUMBER() OVER (PARTITION BY n.AttributeId ORDER BY n.ValueText),
       n.ValueSlug
FROM @needVals n WHERE n.ExistingId IS NULL AND n.SlugTakenBy IS NULL;
INSERT @ins VALUES (N'ProductAttributeValues', @@ROWCOUNT);
UPDATE n SET NewId = v.Id FROM @needVals n JOIN @newVals v ON v.AttributeId = n.AttributeId AND v.Value = n.ValueText;
UPDATE s SET AttributeValueId = ISNULL(n.ExistingId, n.NewId)
FROM @spec s JOIN @needVals n ON n.AttributeId = s.AttributeId AND n.ValueText = s.ValueText
WHERE s.Kind = 'O';

-- Sản phẩm
DECLARE @newP TABLE (Id int, Slug varchar(200));
INSERT dbo.Products (Name, Slug, Description, Price, Discount, InStock, CategoryId, BrandId, IsActive, IsFeatured, CreatedAt, UpdatedAt)
OUTPUT inserted.Id, inserted.Slug INTO @newP
SELECT d.Name, d.ProductSlug, d.Specs, d.Original,
       CASE WHEN d.Price >= d.Original THEN 0 ELSE CAST(ROUND(100 * (1 - d.Price / d.Original), 2) AS decimal(5,2)) END,
       r.Qty, r.CategoryId, @BrandId, 1, 0, GETUTCDATE(), NULL
FROM @demo d JOIN @plan p ON p.Ord = d.Ord AND p.Status = N'thêm mới'
JOIN @roots r ON r.GroupCode = d.GroupCode
ORDER BY d.Ord;
INSERT @ins VALUES (N'Products', @@ROWCOUNT);
UPDATE p SET ProductId = n.Id FROM @plan p JOIN @newP n ON n.Slug = p.ProductSlug;

-- Ảnh chính
DECLARE @newImg TABLE (Id int, ProductId int);
INSERT dbo.ProductImages (ProductId, SysFileId, ImageUrl, IsMain, FileType, FileSize, DisplayOrder, AltText, Title, CreatedAt, UploadedAt, IsActive, CreatedBy)
OUTPUT inserted.Id, inserted.ProductId INTO @newImg
SELECT p.ProductId, NULL, d.ImageUrl, 1, N'image/webp', d.FileSize, 0, d.Name, LEFT(d.Name, 100), GETDATE(), GETDATE(), 1, N'22_seed_gear_demo'
FROM @plan p JOIN @demo d ON d.Ord = p.Ord WHERE p.ProductId IS NOT NULL
ORDER BY p.Ord;
INSERT @ins VALUES (N'ProductImages', @@ROWCOUNT);
UPDATE p SET ImageId = i.Id FROM @plan p JOIN @newImg i ON i.ProductId = p.ProductId;

-- Biến thể mặc định
DECLARE @newV TABLE (Id int, ProductId int);
INSERT dbo.ProductVariants (ProductId, SKU, Price, CompareAtPrice, CostPrice, StockQuantity, Barcode, IsActive,
                            Name, ImageId, IsDefault, DisplayOrder, UpdatedAt, CreatedAt)
OUTPUT inserted.Id, inserted.ProductId INTO @newV
SELECT p.ProductId, d.Sku, d.Price, CASE WHEN d.Original > d.Price THEN d.Original END, NULL, r.Qty, NULL, 1,
       N'Tiêu chuẩn', p.ImageId, 1, 0, NULL, @now
FROM @plan p JOIN @demo d ON d.Ord = p.Ord JOIN @roots r ON r.GroupCode = d.GroupCode
WHERE p.ProductId IS NOT NULL
ORDER BY p.Ord;
INSERT @ins VALUES (N'ProductVariants', @@ROWCOUNT);
UPDATE p SET VariantId = v.Id FROM @plan p JOIN @newV v ON v.ProductId = p.ProductId;

-- Tồn kho theo biến thể + dòng mở sổ
DECLARE @newInv TABLE (Id int, VariantId int, Qty int);
INSERT dbo.Inventories (ProductId, VariantId, CurrentStock, MinimumStock, ReorderPoint, AverageCost, LastPurchasePrice, LastUpdated, Location, [Status])
OUTPUT inserted.Id, inserted.VariantId, inserted.CurrentStock INTO @newInv
SELECT p.ProductId, p.VariantId, r.Qty, 5, 10, 0, 0, GETDATE(), NULL,
       CASE WHEN r.Qty <= 0 THEN 3 WHEN r.Qty <= 5 THEN 2 ELSE 1 END          -- StockLedger.ComputeStatus (MinimumStock = 5)
FROM @plan p JOIN @demo d ON d.Ord = p.Ord JOIN @roots r ON r.GroupCode = d.GroupCode
WHERE p.VariantId IS NOT NULL
ORDER BY p.Ord;
INSERT @ins VALUES (N'Inventories', @@ROWCOUNT);
UPDATE p SET InventoryId = i.Id FROM @plan p JOIN @newInv i ON i.VariantId = p.VariantId;

INSERT dbo.InventoryHistories (InventoryId, TransactionType, Quantity, UnitCost, TransactionDate, ReferenceId, ReferenceType, Notes, CreatedBy)
SELECT i.Id, N'Adjustment', i.Qty, 0, GETDATE(), NULL, N'Manual', N'Tồn đầu kỳ dữ liệu demo (22_seed_gear_demo)', N'22_seed_gear_demo'
FROM @newInv i ORDER BY i.Id;
INSERT @ins VALUES (N'InventoryHistories', @@ROWCOUNT);

-- Thông số
INSERT dbo.ProductSpecValues (ProductId, AttributeId, AttributeValueId, TextValue, NumberValue, BoolValue, DisplayOrder)
SELECT p.ProductId, s.AttributeId,
       CASE WHEN s.Kind = 'O' THEN s.AttributeValueId END,
       NULL,
       CASE WHEN s.Kind = 'N' THEN s.Num END,
       CASE WHEN s.Kind = 'B' THEN s.Bool END,
       ISNULL(ca.DisplayOrder, 0)
FROM @spec s
JOIN @plan p ON p.DemoSlug = s.DemoSlug AND p.ProductId IS NOT NULL
JOIN @demo d ON d.Ord = p.Ord
JOIN @roots r ON r.GroupCode = d.GroupCode
LEFT JOIN dbo.CategoryAttributes ca ON ca.GroupId = r.GroupId AND ca.CategoryId IS NULL AND ca.AttributeId = s.AttributeId
WHERE NOT (s.Kind = 'O' AND s.AttributeValueId IS NULL)          -- slug giá trị xung đột → bỏ, không bịa
ORDER BY p.Ord, ISNULL(ca.DisplayOrder, 0), s.AttrSlug;
INSERT @ins VALUES (N'ProductSpecValues', @@ROWCOUNT);

-- Hậu kiểm phần vừa thêm (sai → THROW, XACT_ABORT ROLLBACK toàn bộ)
IF EXISTS (SELECT 1 FROM @plan p JOIN @demo d ON d.Ord = p.Ord
           WHERE p.ProductId IS NOT NULL
             AND (p.VariantId IS NULL OR p.ImageId IS NULL OR p.InventoryId IS NULL
                  OR NOT EXISTS (SELECT 1 FROM dbo.ProductSpecValues s WHERE s.ProductId = p.ProductId)))
    THROW 52320, N'22: hậu kiểm — sản phẩm demo mới thiếu biến thể/ảnh/tồn/thông số. ROLLBACK.', 1;
IF EXISTS (SELECT 1 FROM @plan p JOIN dbo.Products pr ON pr.Id = p.ProductId
           JOIN dbo.ProductVariants v ON v.Id = p.VariantId JOIN dbo.Inventories i ON i.Id = p.InventoryId
           WHERE NOT (pr.InStock = v.StockQuantity AND v.StockQuantity = i.CurrentStock))
    THROW 52321, N'22: hậu kiểm — InStock/StockQuantity/CurrentStock không khớp. ROLLBACK.', 1;

COMMIT TRANSACTION;

/* ---------------------------------------------------------------------
   Báo cáo
   --------------------------------------------------------------------- */
PRINT N'';
PRINT N'--- ĐÃ THÊM (chạy lại phải toàn 0) ---';
SELECT Item, Inserted = N FROM @ins ORDER BY CASE Item WHEN N'Brands' THEN 1 WHEN N'ProductAttributeValues' THEN 2 WHEN N'Products' THEN 3
    WHEN N'ProductImages' THEN 4 WHEN N'ProductVariants' THEN 5 WHEN N'Inventories' THEN 6 WHEN N'InventoryHistories' THEN 7 ELSE 8 END;
SET @msg = N'Tổng dòng thêm: ' + CAST((SELECT SUM(N) FROM @ins) AS nvarchar(10))
    + N' — sản phẩm thêm ' + CAST((SELECT COUNT(*) FROM @plan WHERE Status = N'thêm mới') AS nvarchar(10))
    + N', đã có ' + CAST((SELECT COUNT(*) FROM @plan WHERE Status = N'đã có') AS nvarchar(10))
    + N', xung đột ' + CAST((SELECT COUNT(*) FROM @plan WHERE Status = N'XUNG ĐỘT') AS nvarchar(10));
PRINT @msg;

PRINT N'';
PRINT N'--- TRƯỚC / SAU ---';
SELECT b.Item, Truoc = b.N, Sau = CASE b.Item
    WHEN N'Brands (elaptopshop-gear)' THEN (SELECT COUNT(*) FROM dbo.Brands WHERE Slug = @BrandSlug)
    WHEN N'Products (tổng)'           THEN (SELECT COUNT(*) FROM dbo.Products)
    WHEN N'Products demo'             THEN (SELECT COUNT(*) FROM dbo.Products p JOIN @demo d ON d.ProductSlug = p.Slug)
    WHEN N'ProductVariants DEMO-%'    THEN (SELECT COUNT(*) FROM dbo.ProductVariants WHERE SKU LIKE 'DEMO-%')
    WHEN N'Inventories demo'          THEN (SELECT COUNT(*) FROM dbo.Inventories i JOIN dbo.ProductVariants v ON v.Id = i.VariantId WHERE v.SKU LIKE 'DEMO-%')
    WHEN N'ProductImages demo'        THEN (SELECT COUNT(*) FROM dbo.ProductImages i JOIN dbo.Products p ON p.Id = i.ProductId JOIN @demo d ON d.ProductSlug = p.Slug)
    WHEN N'ProductSpecValues demo'    THEN (SELECT COUNT(*) FROM dbo.ProductSpecValues s JOIN dbo.Products p ON p.Id = s.ProductId JOIN @demo d ON d.ProductSlug = p.Slug)
    WHEN N'ProductAttributeValues'    THEN (SELECT COUNT(*) FROM dbo.ProductAttributeValues) END
FROM @before b;

PRINT N'';
PRINT N'--- SẢN PHẨM DEMO ---';
SELECT d.Ord, [Group] = d.GroupCode, ProductId = pr.Id, pr.Slug, v.SKU, VariantId = v.Id,
       FinalPrice = v.Price, ListPrice = v.CompareAtPrice, ProductPrice = pr.Price, pr.Discount,
       Stock = i.CurrentStock, VariantStock = v.StockQuantity, pr.InStock, InventoryId = i.Id, CategoryId = pr.CategoryId,
       MainImage = (SELECT TOP 1 im.ImageUrl FROM dbo.ProductImages im WHERE im.ProductId = pr.Id AND im.IsMain = 1 ORDER BY im.Id),
       SpecRows = (SELECT COUNT(*) FROM dbo.ProductSpecValues s WHERE s.ProductId = pr.Id)
FROM @demo d
LEFT JOIN dbo.ProductVariants v ON v.SKU = d.Sku
LEFT JOIN dbo.Products pr ON pr.Id = v.ProductId AND pr.Slug = d.ProductSlug
LEFT JOIN dbo.Inventories i ON i.VariantId = v.Id
ORDER BY d.Ord;

IF EXISTS (SELECT 1 FROM @plan WHERE Status = N'XUNG ĐỘT')
BEGIN
    PRINT N'';
    PRINT N'--- XUNG ĐỘT (bỏ qua, không ghi đè) ---';
    SELECT DemoSlug, Sku, ProductSlug, Detail FROM @plan WHERE Status = N'XUNG ĐỘT' ORDER BY Ord;
END

/* Kiểm tra cuối: đúng 16 SKU DEMO-, không trùng, mỗi sản phẩm đủ biến thể/tồn/ảnh/thông số */
DECLARE @demoSkus int = (SELECT COUNT(*) FROM dbo.ProductVariants WHERE SKU LIKE 'DEMO-%');
DECLARE @expected int = (SELECT COUNT(DISTINCT v.SKU) FROM dbo.ProductVariants v JOIN @demo d ON d.Sku = v.SKU);
DECLARE @dups int = (SELECT COUNT(*) FROM (SELECT UPPER(SKU) s FROM dbo.ProductVariants WHERE SKU LIKE 'DEMO-%' GROUP BY UPPER(SKU) HAVING COUNT(*) > 1) x);
DECLARE @incomplete int = (
    SELECT COUNT(*) FROM @demo d
    JOIN dbo.ProductVariants v ON v.SKU = d.Sku
    JOIN dbo.Products pr ON pr.Id = v.ProductId
    WHERE NOT (pr.Slug = d.ProductSlug AND v.IsDefault = 1 AND v.IsActive = 1 AND pr.IsActive = 1
               AND (SELECT COUNT(*) FROM dbo.ProductVariants x WHERE x.ProductId = pr.Id) = 1
               AND (SELECT COUNT(*) FROM dbo.Inventories i WHERE i.VariantId = v.Id) = 1
               AND EXISTS (SELECT 1 FROM dbo.Inventories i WHERE i.VariantId = v.Id AND i.CurrentStock = v.StockQuantity AND pr.InStock = v.StockQuantity)
               AND EXISTS (SELECT 1 FROM dbo.ProductImages im WHERE im.ProductId = pr.Id AND im.IsMain = 1 AND im.Id = v.ImageId)
               AND EXISTS (SELECT 1 FROM dbo.ProductSpecValues s WHERE s.ProductId = pr.Id)));
PRINT N'';
SET @msg = N'KIỂM TRA CUỐI: SKU DEMO- = ' + CAST(@demoSkus AS nvarchar(10)) + N' (của seed: ' + CAST(@expected AS nvarchar(10))
    + N'/16), trùng = ' + CAST(@dups AS nvarchar(10)) + N', sản phẩm demo thiếu/sai = ' + CAST(@incomplete AS nvarchar(10));
PRINT @msg;
IF @demoSkus <> 16 OR @expected <> 16 OR @dups <> 0 OR @incomplete <> 0
    THROW 52330, N'22: KIỂM TRA CUỐI KHÔNG ĐẠT — cần đúng 16 SKU DEMO- của seed, không trùng, đủ biến thể/tồn/ảnh/thông số (xem báo cáo và xung đột ở trên).', 1;
PRINT N'OK: đúng 16 SKU DEMO-, không trùng; mỗi sản phẩm demo có 1 biến thể mặc định, 1 dòng tồn, ảnh chính và thông số.';
GO
