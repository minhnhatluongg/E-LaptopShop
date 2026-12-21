:on error exit
/* =====================================================================
   21_catalog_multigroup_rollback.sql — gỡ 21_catalog_multigroup.sql, đưa schema về như TRƯỚC nâng cấp
   (khớp cấu trúc với schema cũ: 53 bảng, không có ProductGroups/CategoryAttributes/ProductSpecValues
   và các cột/index/FK/CHECK mà 21 thêm). Hợp đồng: docs/09_MULTI_GROUP_CATALOG_DESIGN.md
   ---------------------------------------------------------------------
   CHỈ dùng cho DB đã được nâng cấp BẰNG script 21 (có dấu ELS21_* — extended property trên
   dbo.ProductGroups, 21 chỉ ghi khi chính nó tạo bảng ProductGroups). DB tạo mới từ 00_schema_full.sql
   không có dấu → script từ chối ("không có gì để gỡ"): DB đó vốn là schema mới, không có bản "trước".

   Làm gì (tất cả trong MỘT transaction):
     1. Lịch sử kho: các dòng 'Sale' mà 21 đã đổi dương → âm được đổi lại thành dương — CHỈ đúng các Id
        21 đã ghi lại (ELS21_SaleFlipped_*). Dòng Sale âm có sẵn từ trước (seed 18, script 19, API) giữ nguyên.
     2. Tồn kho biến thể: chép Inventories.CurrentStock (dòng theo VariantId) về ProductVariants.StockQuantity,
        rồi xoá các dòng Inventories theo biến thể (Id > ELS21_MaxInventoryIdBefore).
     3. Xoá index/FK/CHECK mới, 3 bảng mới (ProductSpecValues, CategoryAttributes, ProductGroups).
     4. Xoá dữ liệu cấu hình 21 tạo nếu không còn ai dùng: 4 danh mục gốc nhóm mới (không có sản phẩm,
        không có danh mục con), giá trị thuộc tính + thuộc tính mới (không gắn biến thể nào).
     5. Xoá các cột mới (DEFAULT constraint tên hệ thống được tra rồi xoá trước).
   KHÔNG xoá sản phẩm, biến thể, đơn hàng, giỏ hàng của người dùng.

   Từ chối (Force=0) nếu có DỮ LIỆU MỚI phụ thuộc bản nâng cấp — danh sách in ra, ví dụ:
     ProductSpecValues có dòng; CategoryAttributes thêm/sửa so với bộ 21 tạo; nhóm hàng sửa/thêm;
     sản phẩm/danh mục thuộc nhóm khác laptop; biến thể mới (Id > MaxVariantIdBefore) hoặc dùng cột mới;
     tồn kho biến thể lệch StockQuantity; lịch sử kho gắn dòng tồn biến thể; giỏ/đơn có VariantId;
     đơn có IdempotencyKey hoặc snapshot VariantName/ListPrice; sản phẩm IsFeatured; thuộc tính sửa
     DataType/Unit/...; giá trị thuộc tính của 21 đang gắn biến thể; danh sách Id 'Sale' không còn khớp.
   Force=1: vẫn gỡ, in rõ từng mục sẽ MẤT. Vài lỗi không thể ép (HARD): StocktakeItems trỏ dòng tồn biến thể,
   dòng tồn cấp sản phẩm bị gắn VariantId, dấu ELS21_* hỏng/thiếu, thiếu bảng/cột của 21.

   CÁCH CHẠY (bắt buộc cả -v Mode và -v Force; luôn dùng -f 65001 -I):
     1) Xem trước — làm hết trong transaction rồi ROLLBACK, chứng minh DB không đổi:
        sqlcmd -S <server> -d <db> -U <user> -N -l 120 -f 65001 -I -b -v Mode=dryrun Force=0 -i .\Database\21_catalog_multigroup_rollback.sql
     2) Áp dụng (COMMIT):
        sqlcmd -S <server> -d <db> -U <user> -N -l 120 -f 65001 -I -b -v Mode=apply  Force=0 -i .\Database\21_catalog_multigroup_rollback.sql
     LocalDB: sqlcmd -S "(localdb)\MSSQLLocalDB" -d <db> -E -f 65001 -I -b -v Mode=dryrun Force=0 -i ...
     Mật khẩu: sqlcmd hỏi, hoặc biến môi trường SQLCMDPASSWORD (không ghi -P trên dòng lệnh).
     Đường dẫn -i/-o: dùng dấu "\" (sqlcmd hiểu "C:/Users/..." thành tuỳ chọn "/U").
   Thiếu -v Mode hoặc -v Force: sqlcmd báo "'Mode'/'Force' scripting variable not defined" và thoát exit 1
   trước khi gửi lệnh nào (nhờ ":on error exit"). Giá trị khác dryrun/apply, 0/1 → THROW, chưa đổi gì.
   Đừng đặt biến môi trường tên Mode/Force (sqlcmd đọc cả biến môi trường).
   Exit code: 0 = thành công (dry-run: sẵn sàng apply); 1 = lỗi/bị chặn — DB không thay đổi.

   Thứ tự gỡ trên DB đang chạy: dừng/deploy lại API CŨ trước (API mới đọc các cột bị xoá) → backup →
   rollback dryrun → xem → rollback apply. Gỡ xong có thể chạy lại 21 (idempotent) để nâng cấp lại.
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

EXEC sp_set_session_context N'mg21rb.step', 0;

DECLARE @Mode nvarchar(50) = LOWER(LTRIM(RTRIM(N'$(Mode)')));
DECLARE @ForceTxt nvarchar(50) = LTRIM(RTRIM(N'$(Force)'));
IF @Mode NOT IN (N'dryrun', N'apply')
    THROW 52200, N'21-rollback: thiếu hoặc sai -v Mode. Dùng -v Mode=dryrun (xem trước) hoặc -v Mode=apply (áp dụng). Chưa thay đổi gì.', 1;
IF @ForceTxt NOT IN (N'0', N'1')
    THROW 52201, N'21-rollback: thiếu hoặc sai -v Force. Dùng -v Force=0 (từ chối nếu có dữ liệu mới) hoặc -v Force=1 (vẫn gỡ, in phần sẽ mất). Chưa thay đổi gì.', 1;
DECLARE @Force bit = CASE WHEN @ForceTxt = N'1' THEN 1 ELSE 0 END;
IF @@TRANCOUNT > 0
    THROW 52202, N'21-rollback: phiên đang có transaction mở. Chạy script trong một phiên mới.', 1;

DECLARE @compat nvarchar(10) = CAST((SELECT compatibility_level FROM sys.databases WHERE database_id = DB_ID()) AS nvarchar(10));
PRINT N'======================================================================';
PRINT N' 21_catalog_multigroup_rollback — chế độ: ' + UPPER(@Mode)
    + CASE WHEN @Mode = N'dryrun' THEN N' (chạy thử, ROLLBACK cuối)' ELSE N' (COMMIT cuối)' END
    + N', Force=' + @ForceTxt;
PRINT N' Server  : ' + ISNULL(CAST(@@SERVERNAME AS nvarchar(128)), N'?');
PRINT N' Database: ' + DB_NAME() + N'   (compatibility level ' + @compat + N')';
PRINT N' Lúc (UTC): ' + CONVERT(nvarchar(30), SYSUTCDATETIME(), 120);
PRINT N'======================================================================';

/* ---------------------------------------------------------------------
   Kiểm tra đích
   --------------------------------------------------------------------- */
IF OBJECT_ID(N'dbo.Products', N'U') IS NULL OR OBJECT_ID(N'dbo.Categories', N'U') IS NULL
    THROW 52203, N'21-rollback: database này không có dbo.Products / dbo.Categories — sai đích (-d)? Dừng, chưa thay đổi gì.', 1;
IF OBJECT_ID(N'dbo.ProductGroups', N'U') IS NULL
    THROW 52204, N'21-rollback: không có bảng dbo.ProductGroups — 21 chưa được áp dụng (hoặc đã gỡ). Không có gì để gỡ.', 1;

IF OBJECT_ID(N'tempdb..#rb_ctx') IS NOT NULL DROP TABLE #rb_ctx;
IF OBJECT_ID(N'tempdb..#rb_flip') IS NOT NULL DROP TABLE #rb_flip;
IF OBJECT_ID(N'tempdb..#rb_issue') IS NOT NULL DROP TABLE #rb_issue;
IF OBJECT_ID(N'tempdb..#rb_snap') IS NOT NULL DROP TABLE #rb_snap;
IF OBJECT_ID(N'tempdb..#rb_ddl') IS NOT NULL DROP TABLE #rb_ddl;
IF OBJECT_ID(N'tempdb..#rb_log') IS NOT NULL DROP TABLE #rb_log;
IF OBJECT_ID(N'tempdb..#rb_groups') IS NOT NULL DROP TABLE #rb_groups;
IF OBJECT_ID(N'tempdb..#rb_roots') IS NOT NULL DROP TABLE #rb_roots;
IF OBJECT_ID(N'tempdb..#rb_attrs') IS NOT NULL DROP TABLE #rb_attrs;
IF OBJECT_ID(N'tempdb..#rb_vals') IS NOT NULL DROP TABLE #rb_vals;
IF OBJECT_ID(N'tempdb..#rb_binds') IS NOT NULL DROP TABLE #rb_binds;

CREATE TABLE #rb_ctx (
    Mode nvarchar(10) COLLATE DATABASE_DEFAULT NOT NULL, Force bit NOT NULL,
    MaxVariantIdBefore int NULL, MaxInventoryIdBefore int NULL, MaxCategoryIdBefore int NULL,
    MaxAttributeIdBefore int NULL, MaxAttributeValueIdBefore int NULL, MaxInventoryHistoryIdBefore int NULL,
    DdlPresentBefore int NULL, SaleFlippedCount int NULL, AppliedAtUtc nvarchar(50) COLLATE DATABASE_DEFAULT NULL,
    FlipRanges int NULL, FlipIds bigint NULL, SaleRestored int NULL);

;WITH ep AS (SELECT name, v = CAST(value AS nvarchar(4000)) FROM sys.extended_properties
             WHERE class = 1 AND major_id = OBJECT_ID(N'dbo.ProductGroups') AND minor_id = 0 AND name LIKE N'ELS21[_]%')
INSERT #rb_ctx (Mode, Force, MaxVariantIdBefore, MaxInventoryIdBefore, MaxCategoryIdBefore, MaxAttributeIdBefore,
                MaxAttributeValueIdBefore, MaxInventoryHistoryIdBefore, DdlPresentBefore, SaleFlippedCount, AppliedAtUtc)
SELECT @Mode, @Force,
       (SELECT TRY_CAST(v AS int) FROM ep WHERE name = N'ELS21_MaxVariantIdBefore'),
       (SELECT TRY_CAST(v AS int) FROM ep WHERE name = N'ELS21_MaxInventoryIdBefore'),
       (SELECT TRY_CAST(v AS int) FROM ep WHERE name = N'ELS21_MaxCategoryIdBefore'),
       (SELECT TRY_CAST(v AS int) FROM ep WHERE name = N'ELS21_MaxAttributeIdBefore'),
       (SELECT TRY_CAST(v AS int) FROM ep WHERE name = N'ELS21_MaxAttributeValueIdBefore'),
       (SELECT TRY_CAST(v AS int) FROM ep WHERE name = N'ELS21_MaxInventoryHistoryIdBefore'),
       (SELECT TRY_CAST(v AS int) FROM ep WHERE name = N'ELS21_DdlPresentBefore'),
       ISNULL((SELECT TRY_CAST(v AS int) FROM ep WHERE name = N'ELS21_SaleFlippedCount'), 0),
       (SELECT v FROM ep WHERE name = N'ELS21_AppliedAtUtc');

IF (SELECT MaxVariantIdBefore FROM #rb_ctx) IS NULL
    THROW 52205, N'21-rollback: không có dấu ELS21_* trên dbo.ProductGroups — 21 không được áp dụng bởi script này (ví dụ DB tạo mới từ 00_schema_full.sql đã có sẵn schema mới). Không có gì để gỡ.', 1;

DECLARE @missMarks nvarchar(400) = (
    SELECT STRING_AGG(m.n, N', ') FROM #rb_ctx c
    CROSS APPLY (VALUES (N'MaxInventoryIdBefore', c.MaxInventoryIdBefore), (N'MaxCategoryIdBefore', c.MaxCategoryIdBefore),
                        (N'MaxAttributeIdBefore', c.MaxAttributeIdBefore), (N'MaxAttributeValueIdBefore', c.MaxAttributeValueIdBefore),
                        (N'MaxInventoryHistoryIdBefore', c.MaxInventoryHistoryIdBefore), (N'DdlPresentBefore', c.DdlPresentBefore)) m(n, v)
    WHERE m.v IS NULL);
IF @missMarks IS NOT NULL
BEGIN
    DECLARE @mm nvarchar(800) = N'21-rollback: dấu ELS21_* thiếu/hỏng (' + @missMarks + N') — không gỡ tự động được. Dừng, chưa thay đổi gì.';
    THROW 52206, @mm, 1;
END

/* Danh sách Id 'Sale' 21 đã đổi dấu: "a-b,c,..." trong ELS21_SaleFlipped_NNN (không dùng STRING_SPLIT để chạy cả compat < 130) */
CREATE TABLE #rb_flip (lo int NOT NULL, hi int NOT NULL);
;WITH src AS (SELECT s = CAST(CAST(CAST(value AS varchar(8000)) AS varchar(max)) + ',' AS varchar(max))
              FROM sys.extended_properties
              WHERE class = 1 AND major_id = OBJECT_ID(N'dbo.ProductGroups') AND minor_id = 0 AND name LIKE N'ELS21[_]SaleFlipped[_]%'),
      sp AS (SELECT tok = CAST(LEFT(s, CHARINDEX(',', s) - 1) AS varchar(40)), rest = CAST(STUFF(s, 1, CHARINDEX(',', s), '') AS varchar(max)) FROM src
             UNION ALL
             SELECT CAST(LEFT(rest, CHARINDEX(',', rest) - 1) AS varchar(40)), CAST(STUFF(rest, 1, CHARINDEX(',', rest), '') AS varchar(max))
             FROM sp WHERE rest <> '')
INSERT #rb_flip (lo, hi)
SELECT TRY_CAST(CASE WHEN CHARINDEX('-', tok) > 0 THEN LEFT(tok, CHARINDEX('-', tok) - 1) ELSE tok END AS int),
       TRY_CAST(CASE WHEN CHARINDEX('-', tok) > 0 THEN SUBSTRING(tok, CHARINDEX('-', tok) + 1, 20) ELSE tok END AS int)
FROM sp WHERE tok <> ''
OPTION (MAXRECURSION 0);
UPDATE #rb_ctx SET FlipRanges = (SELECT COUNT(*) FROM #rb_flip), FlipIds = (SELECT ISNULL(SUM(CAST(hi - lo + 1 AS bigint)), 0) FROM #rb_flip);
IF EXISTS (SELECT 1 FROM #rb_flip WHERE lo IS NULL OR hi IS NULL OR hi < lo)
   OR (SELECT FlipIds FROM #rb_ctx) <> (SELECT SaleFlippedCount FROM #rb_ctx)
    THROW 52207, N'21-rollback: danh sách ELS21_SaleFlipped_* không khớp ELS21_SaleFlippedCount — dấu hỏng, không gỡ tự động được. Dừng.', 1;

/* Đối tượng 21 tạo, theo thứ tự XOÁ. Phase 1 = index/FK/CHECK/bảng; Phase 2 = cột (sau khi xoá dữ liệu cấu hình). */
CREATE TABLE #rb_ddl (
    Seq int PRIMARY KEY, Phase tinyint NOT NULL, Kind varchar(10) COLLATE DATABASE_DEFAULT NOT NULL,
    Tbl sysname COLLATE DATABASE_DEFAULT NOT NULL, Name sysname COLLATE DATABASE_DEFAULT NOT NULL, Present bit NULL);
INSERT #rb_ddl (Seq, Phase, Kind, Tbl, Name) VALUES
 (10, 1, 'INDEX', 'Categories',             'IX_Categories_GroupId'),
 (11, 1, 'INDEX', 'Inventories',            'UX_Inventories_Product_NoVariant'),
 (12, 1, 'INDEX', 'Inventories',            'UX_Inventories_Variant'),
 (13, 1, 'INDEX', 'OrderItems',             'IX_OrderItems_VariantId'),
 (14, 1, 'INDEX', 'Orders',                 'UX_Orders_User_IdempotencyKey'),
 (15, 1, 'INDEX', 'ProductAttributeValues', 'UX_PAV_Attribute_Slug'),
 (16, 1, 'INDEX', 'ProductVariants',        'IX_ProductVariants_ImageId'),
 (17, 1, 'INDEX', 'ProductVariants',        'UX_ProductVariants_Barcode'),
 (18, 1, 'INDEX', 'ProductVariants',        'UX_ProductVariants_Product_Default'),
 (19, 1, 'INDEX', 'ShoppingCartItems',      'IX_ShoppingCartItems_VariantId'),
 (20, 1, 'INDEX', 'ShoppingCartItems',      'UX_ShoppingCartItems_Cart_Product_NoVariant'),
 (21, 1, 'INDEX', 'ShoppingCartItems',      'UX_ShoppingCartItems_Cart_Variant'),
 (30, 1, 'FK',    'Categories',             'FK_Categories_ProductGroups'),
 (31, 1, 'FK',    'ProductVariants',        'FK_ProductVariants_ProductImages'),
 (32, 1, 'FK',    'Inventories',            'FK_Inventories_ProductVariants'),
 (33, 1, 'FK',    'ShoppingCartItems',      'FK_ShoppingCartItems_ProductVariants'),
 (34, 1, 'FK',    'OrderItems',             'FK_OrderItems_ProductVariants'),
 (40, 1, 'CHECK', 'ProductAttributes',      'CK_ProductAttributes_DataType'),
 (41, 1, 'CHECK', 'ProductVariants',        'CK_ProductVariants_CompareAtPrice'),
 (42, 1, 'CHECK', 'ProductVariants',        'CK_ProductVariants_Price'),
 (43, 1, 'CHECK', 'Inventories',            'CK_Inventories_CurrentStock_NonNegative'),
 (50, 1, 'TABLE', 'ProductSpecValues',      'ProductSpecValues'),
 (51, 1, 'TABLE', 'CategoryAttributes',     'CategoryAttributes'),
 (52, 1, 'TABLE', 'ProductGroups',          'ProductGroups'),
 (60, 2, 'COLUMN', 'Categories',             'GroupId'),
 (61, 2, 'COLUMN', 'Products',               'IsFeatured'),
 (62, 2, 'COLUMN', 'ProductAttributes',      'DataType'),
 (63, 2, 'COLUMN', 'ProductAttributes',      'Unit'),
 (64, 2, 'COLUMN', 'ProductAttributes',      'Description'),
 (65, 2, 'COLUMN', 'ProductAttributes',      'MinValue'),
 (66, 2, 'COLUMN', 'ProductAttributes',      'MaxValue'),
 (67, 2, 'COLUMN', 'ProductAttributeValues', 'Slug'),
 (68, 2, 'COLUMN', 'ProductVariants',        'Name'),
 (69, 2, 'COLUMN', 'ProductVariants',        'ImageId'),
 (70, 2, 'COLUMN', 'ProductVariants',        'IsDefault'),
 (71, 2, 'COLUMN', 'ProductVariants',        'DisplayOrder'),
 (72, 2, 'COLUMN', 'ProductVariants',        'UpdatedAt'),
 (73, 2, 'COLUMN', 'Inventories',            'VariantId'),
 (74, 2, 'COLUMN', 'ShoppingCartItems',      'VariantId'),
 (75, 2, 'COLUMN', 'OrderItems',             'VariantId'),
 (76, 2, 'COLUMN', 'OrderItems',             'ProductName'),
 (77, 2, 'COLUMN', 'OrderItems',             'VariantName'),
 (78, 2, 'COLUMN', 'OrderItems',             'ListPrice'),
 (79, 2, 'COLUMN', 'Orders',                 'IdempotencyKey');

IF OBJECT_ID(N'tempdb..#rb_ddl_state') IS NOT NULL DROP PROCEDURE #rb_ddl_state;
EXEC (N'CREATE PROCEDURE #rb_ddl_state AS
BEGIN
    SET NOCOUNT ON;
    UPDATE d SET Present = CASE d.Kind
        WHEN ''TABLE''  THEN CASE WHEN OBJECT_ID(N''dbo.'' + d.Name, N''U'') IS NULL THEN 0 ELSE 1 END
        WHEN ''COLUMN'' THEN CASE WHEN COL_LENGTH(N''dbo.'' + d.Tbl, d.Name) IS NULL THEN 0 ELSE 1 END
        WHEN ''INDEX''  THEN CASE WHEN EXISTS (SELECT 1 FROM sys.indexes i WHERE i.object_id = OBJECT_ID(N''dbo.'' + d.Tbl) AND i.name = d.Name) THEN 1 ELSE 0 END
        ELSE CASE WHEN EXISTS (SELECT 1 FROM sys.objects o WHERE o.name = d.Name AND o.parent_object_id = OBJECT_ID(N''dbo.'' + d.Tbl)) THEN 1 ELSE 0 END
    END
    FROM #rb_ddl d;
END');
EXEC #rb_ddl_state;

-- Bảng/cột của 21 phải còn đủ (các batch sau tham chiếu trực tiếp). Thiếu index/FK/CHECK thì chỉ bỏ qua khi xoá.
DECLARE @missObj nvarchar(max) = (SELECT STRING_AGG(CAST(Tbl + CASE WHEN Kind = 'TABLE' THEN '' ELSE '.' + Name END AS nvarchar(max)), N', ')
                                  FROM #rb_ddl WHERE Kind IN ('TABLE', 'COLUMN') AND Present = 0);
IF @missObj IS NOT NULL
BEGIN
    DECLARE @mo nvarchar(max) = N'21-rollback: thiếu bảng/cột mà 21 tạo (' + @missObj + N') — DB không ở trạng thái sau 21, không gỡ tự động được. Dừng, chưa thay đổi gì.';
    THROW 52208, @mo, 1;
END

/* Dữ liệu cấu hình 21 tạo (giống 21, để nhận biết phần bị sửa/thêm sau đó) --------------------------- */
CREATE TABLE #rb_groups (Id int NOT NULL, Code varchar(50) COLLATE DATABASE_DEFAULT NOT NULL,
    Name nvarchar(100) COLLATE DATABASE_DEFAULT NOT NULL, Description nvarchar(500) COLLATE DATABASE_DEFAULT NULL,
    Icon varchar(50) COLLATE DATABASE_DEFAULT NULL, DisplayOrder int NOT NULL);
INSERT #rb_groups VALUES
 (1, 'laptop',     N'Laptop',         N'Laptop văn phòng, gaming, đồ họa và máy trạm.',          'laptop',   1),
 (2, 'pc',         N'PC Gaming',      N'Máy tính để bàn lắp sẵn cho chơi game và làm việc.',     'pc-case',  2),
 (3, 'ghe-gaming', N'Ghế gaming',     N'Ghế gaming và ghế công thái học.',                       'armchair', 3),
 (4, 'chuot',      N'Chuột máy tính', N'Chuột gaming, chuột không dây và chuột công thái học.',  'mouse',    4),
 (5, 'ban-phim',   N'Bàn phím',       N'Bàn phím cơ, bàn phím không dây.',                       'keyboard', 5);

CREATE TABLE #rb_roots (Slug varchar(200) COLLATE DATABASE_DEFAULT NOT NULL PRIMARY KEY);
INSERT #rb_roots VALUES ('pc-gaming'), ('ghe-gaming'), ('chuot-may-tinh'), ('ban-phim');

CREATE TABLE #rb_attrs (Slug varchar(80) COLLATE DATABASE_DEFAULT NOT NULL PRIMARY KEY, Name nvarchar(50) COLLATE DATABASE_DEFAULT NOT NULL,
    DataType varchar(20) COLLATE DATABASE_DEFAULT NOT NULL, Unit nvarchar(20) COLLATE DATABASE_DEFAULT NULL,
    MinValue decimal(18,4) NULL, MaxValue decimal(18,4) NULL, Legacy bit NOT NULL);
INSERT #rb_attrs VALUES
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

CREATE TABLE #rb_vals (AttrSlug varchar(80) COLLATE DATABASE_DEFAULT NOT NULL, Value nvarchar(100) COLLATE DATABASE_DEFAULT NOT NULL,
    Slug varchar(120) COLLATE DATABASE_DEFAULT NOT NULL);
INSERT #rb_vals VALUES
 ('chat-lieu', N'Da PU', 'da-pu'), ('chat-lieu', N'Lưới', 'luoi'), ('chat-lieu', N'Vải', 'vai'),
 ('tay-vin', N'Cố định', 'co-dinh'), ('tay-vin', N'2D', '2d'), ('tay-vin', N'3D', '3d'), ('tay-vin', N'4D', '4d'),
 ('ket-noi', N'USB', 'usb'), ('ket-noi', N'USB-C', 'usb-c'), ('ket-noi', N'Không dây 2.4GHz', 'khong-day-2-4ghz'), ('ket-noi', N'Bluetooth', 'bluetooth'),
 ('layout', N'Full size', 'full-size'), ('layout', N'TKL', 'tkl'), ('layout', N'75%', '75'), ('layout', N'68 phím', '68-phim'),
 ('switch', N'Red', 'red'), ('switch', N'Brown', 'brown'), ('switch', N'Blue', 'blue'), ('switch', N'Yellow', 'yellow'), ('switch', N'Linear', 'linear'),
 ('led', N'RGB', 'rgb'), ('led', N'Đơn sắc', 'don-sac'), ('led', N'Không LED', 'khong-led'),
 ('tinh-nang', N'Cuộn ngang', 'cuon-ngang'), ('tinh-nang', N'Silent click', 'silent-click'), ('tinh-nang', N'Núm xoay', 'num-xoay');

CREATE TABLE #rb_binds (GroupCode varchar(50) COLLATE DATABASE_DEFAULT NOT NULL, Ord int NOT NULL, AttrSlug varchar(80) COLLATE DATABASE_DEFAULT NOT NULL,
    Req bit NOT NULL, Flt bit NOT NULL, Cmp bit NOT NULL, Card bit NOT NULL, Var bit NOT NULL,
    Template nvarchar(100) COLLATE DATABASE_DEFAULT NULL, Section nvarchar(100) COLLATE DATABASE_DEFAULT NULL);
INSERT #rb_binds VALUES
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

CREATE TABLE #rb_issue (
    Seq int IDENTITY PRIMARY KEY, Code varchar(30) COLLATE DATABASE_DEFAULT NOT NULL,
    Blocking bit NOT NULL, Hard bit NOT NULL, Detail nvarchar(600) COLLATE DATABASE_DEFAULT NOT NULL);
CREATE TABLE #rb_log (
    Seq int IDENTITY PRIMARY KEY, Step nvarchar(80) COLLATE DATABASE_DEFAULT NOT NULL, Rows int NOT NULL,
    Note nvarchar(400) COLLATE DATABASE_DEFAULT NULL);

/* Ảnh chụp chỉ dùng cột/bảng CŨ (chạy được cả trước và sau khi gỡ) — để chứng minh dry-run không đổi gì */
CREATE TABLE #rb_snap (
    Phase nvarchar(20) COLLATE DATABASE_DEFAULT NOT NULL,
    Tables int, Columns int, Indexes int, FKs int, Checks int, Defaults int, ExtProps int,
    Products int, Categories int, Attributes int, AttributeValues int, Variants int, Inventories int, Histories int,
    FpProducts int, FpCategories int, FpVariants int, FpInventories int, FpHistories int, FpAttributes int, FpOrderItems int,
    SaleNeg int, SalePos int);

IF OBJECT_ID(N'tempdb..#rb_report') IS NOT NULL DROP PROCEDURE #rb_report;
EXEC (N'CREATE PROCEDURE #rb_report @Phase nvarchar(20) AS
BEGIN
    SET NOCOUNT ON;
    INSERT #rb_snap
    SELECT @Phase,
        (SELECT COUNT(*) FROM sys.tables t WHERE t.is_ms_shipped = 0 AND t.schema_id = SCHEMA_ID(N''dbo'')),
        (SELECT COUNT(*) FROM sys.columns c JOIN sys.tables t ON t.object_id = c.object_id WHERE t.is_ms_shipped = 0 AND t.schema_id = SCHEMA_ID(N''dbo'')),
        (SELECT COUNT(*) FROM sys.indexes i JOIN sys.tables t ON t.object_id = i.object_id WHERE t.is_ms_shipped = 0 AND i.type > 0 AND t.schema_id = SCHEMA_ID(N''dbo'')),
        (SELECT COUNT(*) FROM sys.foreign_keys WHERE schema_id = SCHEMA_ID(N''dbo'')),
        (SELECT COUNT(*) FROM sys.check_constraints WHERE schema_id = SCHEMA_ID(N''dbo'')),
        (SELECT COUNT(*) FROM sys.default_constraints WHERE schema_id = SCHEMA_ID(N''dbo'')),
        (SELECT COUNT(*) FROM sys.extended_properties),
        (SELECT COUNT(*) FROM dbo.Products),
        (SELECT COUNT(*) FROM dbo.Categories),
        (SELECT COUNT(*) FROM dbo.ProductAttributes),
        (SELECT COUNT(*) FROM dbo.ProductAttributeValues),
        (SELECT COUNT(*) FROM dbo.ProductVariants),
        (SELECT COUNT(*) FROM dbo.Inventories),
        (SELECT COUNT(*) FROM dbo.InventoryHistories),
        (SELECT CHECKSUM_AGG(BINARY_CHECKSUM(Id, Slug, Name, Price, Discount, CategoryId, BrandId, InStock, IsActive)) FROM dbo.Products),
        (SELECT CHECKSUM_AGG(BINARY_CHECKSUM(Id, Slug, Name, ParentId, IsActive, IsDeleted, DisplayOrder)) FROM dbo.Categories),
        (SELECT CHECKSUM_AGG(BINARY_CHECKSUM(Id, ProductId, SKU, Price, CompareAtPrice, StockQuantity, Barcode, IsActive)) FROM dbo.ProductVariants),
        (SELECT CHECKSUM_AGG(BINARY_CHECKSUM(Id, ProductId, CurrentStock, [Status], AverageCost)) FROM dbo.Inventories),
        (SELECT CHECKSUM_AGG(BINARY_CHECKSUM(Id, InventoryId, TransactionType, Quantity, ReferenceId)) FROM dbo.InventoryHistories),
        (SELECT CHECKSUM_AGG(x.c) FROM (SELECT c = BINARY_CHECKSUM(1, Id, Slug, Name, IsActive) FROM dbo.ProductAttributes
                                         UNION ALL SELECT BINARY_CHECKSUM(2, Id, AttributeId, Value, DisplayOrder) FROM dbo.ProductAttributeValues) x),
        (SELECT CHECKSUM_AGG(BINARY_CHECKSUM(Id, OrderId, ProductId, Quantity, UnitPrice)) FROM dbo.OrderItems),
        (SELECT COUNT(*) FROM dbo.InventoryHistories WHERE TransactionType = N''Sale'' AND Quantity < 0),
        (SELECT COUNT(*) FROM dbo.InventoryHistories WHERE TransactionType = N''Sale'' AND Quantity > 0);
    SELECT Phase, Tables, Columns, Indexes, FKs, Checks, Defaults, ExtProps, Products, Categories, Attributes,
           AttributeValues, Variants, Inventories, Histories, SaleNeg, SalePos
    FROM #rb_snap WHERE Phase = @Phase;
    SELECT Phase, FpProducts, FpCategories, FpVariants, FpInventories, FpHistories, FpAttributes, FpOrderItems
    FROM #rb_snap WHERE Phase = @Phase;
END');

PRINT N'';
DECLARE @appliedAt nvarchar(50) = (SELECT AppliedAtUtc FROM #rb_ctx);
PRINT N'Dấu nâng cấp ELS21_* (ghi lúc ' + ISNULL(@appliedAt, N'?') + N' UTC):';
SELECT MaxVariantIdBefore, MaxInventoryIdBefore, MaxCategoryIdBefore, MaxAttributeIdBefore, MaxAttributeValueIdBefore,
       MaxInventoryHistoryIdBefore, DdlPresentBefore, SaleFlippedCount, FlipRanges
FROM #rb_ctx;

PRINT N'';
PRINT N'--- SỐ LIỆU TRƯỚC ---';
EXEC #rb_report N'TRƯỚC';

EXEC sp_set_session_context N'mg21rb.step', 1;
GO

/* =====================================================================
   Bước 2 — tìm dữ liệu mới phụ thuộc bản nâng cấp
   ===================================================================== */
IF @@TRANCOUNT <> 0 OR ISNULL(CAST(SESSION_CONTEXT(N'mg21rb.step') AS int), 0) <> 1
BEGIN
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    RAISERROR(N'21-rollback: bước trước chưa hoàn tất — dừng. DB không thay đổi.', 16, 1);
    SET NOEXEC ON;
END
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @MaxVar int, @MaxInv int, @MaxCat int, @MaxAttr int, @MaxPav int, @MaxHist int, @DdlBefore int, @FlipCnt int, @Force bit;
SELECT @MaxVar = MaxVariantIdBefore, @MaxInv = MaxInventoryIdBefore, @MaxCat = MaxCategoryIdBefore, @MaxAttr = MaxAttributeIdBefore,
       @MaxPav = MaxAttributeValueIdBefore, @MaxHist = MaxInventoryHistoryIdBefore, @DdlBefore = DdlPresentBefore,
       @FlipCnt = SaleFlippedCount, @Force = Force
FROM #rb_ctx;
DECLARE @LaptopGroupId int = (SELECT Id FROM dbo.ProductGroups WHERE Code = 'laptop');

-- HARD: không thể ép bằng Force
INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'INV_OLD_ROW_VARIANT', 1, 1, CONCAT(N'Inventories.Id ', Id, N' (sản phẩm ', ProductId, N') có từ trước 21 nhưng nay gắn VariantId ', VariantId,
       N' — không biết trả về đâu; sửa tay (đặt VariantId = NULL hoặc chuyển tồn) rồi chạy lại')
FROM dbo.Inventories WHERE VariantId IS NOT NULL AND Id <= @MaxInv ORDER BY Id;

IF OBJECT_ID(N'dbo.StocktakeItems', N'U') IS NOT NULL
    INSERT #rb_issue (Code, Blocking, Hard, Detail)
    SELECT 'STOCKTAKE_VARIANT', 1, 1, CONCAT(N'StocktakeItems.Id ', s.Id, N' trỏ dòng tồn biến thể Inventories.Id ', i.Id, N' (biến thể ', i.VariantId,
           N') — FK không cho xoá dòng tồn; không xoá phiếu kiểm kê tự động')
    FROM dbo.StocktakeItems s JOIN dbo.Inventories i ON i.Id = s.InventoryId
    WHERE i.VariantId IS NOT NULL ORDER BY s.Id;

-- Chặn (Force=1 vẫn gỡ, dữ liệu dưới đây mất/không khôi phục)
IF @DdlBefore > 0
    INSERT #rb_issue (Code, Blocking, Hard, Detail)
    VALUES ('DDL_PREEXISTED', 1, 0, CONCAT(N'Trước khi chạy 21 đã có ', @DdlBefore, N' đối tượng schema của bản nâng cấp (tạo bằng cách khác) — rollback xoá cả chúng'));

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'SPEC_VALUES', 1, 0, CONCAT(N'Sản phẩm Id ', p.Id, N' (', p.Slug, N'): ', COUNT(*), N' dòng ProductSpecValues — bảng bị xoá')
FROM dbo.ProductSpecValues sv JOIN dbo.Products p ON p.Id = sv.ProductId
GROUP BY p.Id, p.Slug ORDER BY p.Id;

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'CATATTR_CHANGED', 1, 0, CONCAT(N'CategoryAttributes.Id ', ca.Id, N' (nhóm ', g.Code, N', thuộc tính ', a.Slug,
       ISNULL(N', danh mục ' + CAST(ca.CategoryId AS nvarchar(10)), N''), N'): ',
       CASE WHEN ca.CategoryId IS NOT NULL THEN N'cấu hình theo danh mục, thêm sau 21'
            WHEN b.AttrSlug IS NULL THEN N'không thuộc bộ thuộc tính 21 tạo (thêm sau 21)'
            ELSE N'đã sửa so với 21 (thứ tự/cờ/template/section)' END)
FROM dbo.CategoryAttributes ca
JOIN dbo.ProductGroups g ON g.Id = ca.GroupId
JOIN dbo.ProductAttributes a ON a.Id = ca.AttributeId
LEFT JOIN #rb_binds b ON b.GroupCode = g.Code AND b.AttrSlug = a.Slug
WHERE ca.CategoryId IS NOT NULL OR b.AttrSlug IS NULL
   OR ca.DisplayOrder <> b.Ord OR ca.IsRequired <> b.Req OR ca.IsFilterable <> b.Flt OR ca.IsComparable <> b.Cmp
   OR ca.ShowOnCard <> b.Card OR ca.IsVariantOption <> b.Var
   OR ISNULL(ca.DisplayTemplate, N'') COLLATE Latin1_General_BIN2 <> ISNULL(b.Template, N'') COLLATE Latin1_General_BIN2
   OR ISNULL(ca.Section, N'') COLLATE Latin1_General_BIN2 <> ISNULL(b.Section, N'') COLLATE Latin1_General_BIN2
ORDER BY ca.Id;

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'GROUP_CHANGED', 1, 0, CONCAT(N'ProductGroups.Id ', g.Id, N' (', g.Code, N'): ',
       CASE WHEN d.Code IS NULL THEN N'nhóm thêm sau 21' ELSE N'đã sửa (tên/mô tả/icon/thứ tự/ẩn hiện)' END)
FROM dbo.ProductGroups g LEFT JOIN #rb_groups d ON d.Code = g.Code
WHERE d.Code IS NULL
   OR g.Name COLLATE Latin1_General_BIN2 <> d.Name COLLATE Latin1_General_BIN2
   OR ISNULL(g.Description, N'') COLLATE Latin1_General_BIN2 <> ISNULL(d.Description, N'') COLLATE Latin1_General_BIN2
   OR ISNULL(g.Icon, '') COLLATE Latin1_General_BIN2 <> ISNULL(d.Icon, '') COLLATE Latin1_General_BIN2
   OR g.DisplayOrder <> d.DisplayOrder OR g.IsActive <> 1 OR g.UpdatedAt IS NOT NULL
ORDER BY g.Id;

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'PRODUCT_GROUP', 1, 0, CONCAT(N'Sản phẩm Id ', p.Id, N' (', p.Slug, N') thuộc nhóm ', g.Code, N' qua danh mục ', c.Id, N' ', c.Slug,
       N' — sau rollback không còn nhóm (hiện như laptop)')
FROM dbo.Products p JOIN dbo.Categories c ON c.Id = p.CategoryId JOIN dbo.ProductGroups g ON g.Id = c.GroupId
WHERE c.GroupId <> @LaptopGroupId ORDER BY p.Id;

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'CATEGORY_GROUP', 1, 0, CONCAT(N'Danh mục Id ', c.Id, N' (', c.Slug, N') thuộc nhóm ', g.Code,
       N' — không phải danh mục gốc 21 tạo; giữ lại nhưng mất nhóm')
FROM dbo.Categories c JOIN dbo.ProductGroups g ON g.Id = c.GroupId
WHERE c.GroupId <> @LaptopGroupId
  AND NOT (c.Id > @MaxCat AND c.CreatedBy = N'21_catalog_multigroup' AND c.ParentId IS NULL
           AND c.Slug IN (SELECT Slug FROM #rb_roots))
ORDER BY c.Id;

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'VARIANT_NEW', 1, 0, CONCAT(N'Biến thể Id ', v.Id, N' (SKU ', v.SKU, N', sản phẩm ', v.ProductId, N') tạo sau 21 — giữ lại nhưng mất Name/ImageId/IsDefault/DisplayOrder và dòng tồn riêng')
FROM dbo.ProductVariants v WHERE v.Id > @MaxVar ORDER BY v.Id;

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'VARIANT_FIELDS', 1, 0, CONCAT(N'Biến thể Id ', v.Id, N' (SKU ', v.SKU, N'): dùng cột mới (',
       CONCAT_WS(N', ', CASE WHEN v.Name IS NOT NULL THEN N'Name' END, CASE WHEN v.ImageId IS NOT NULL THEN N'ImageId' END,
                 CASE WHEN v.IsDefault = 1 THEN N'IsDefault' END, CASE WHEN v.DisplayOrder <> 0 THEN N'DisplayOrder' END,
                 CASE WHEN v.UpdatedAt IS NOT NULL THEN N'UpdatedAt' END), N') — mất khi xoá cột')
FROM dbo.ProductVariants v
WHERE v.Id <= @MaxVar AND (v.Name IS NOT NULL OR v.ImageId IS NOT NULL OR v.IsDefault = 1 OR v.DisplayOrder <> 0 OR v.UpdatedAt IS NOT NULL)
ORDER BY v.Id;

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'INV_STOCK_DIFF', 1, 0, CONCAT(N'Biến thể Id ', v.Id, N' (SKU ', v.SKU, N'): Inventories.CurrentStock = ', i.CurrentStock,
       N' nhưng StockQuantity = ', v.StockQuantity, N' — rollback chép ', i.CurrentStock, N' vào StockQuantity')
FROM dbo.Inventories i JOIN dbo.ProductVariants v ON v.Id = i.VariantId
WHERE v.Id <= @MaxVar AND i.CurrentStock <> v.StockQuantity ORDER BY v.Id;

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'HIST_ON_VARIANT_INV', 1, 0, CONCAT(N'Inventories.Id ', i.Id, N' (biến thể ', i.VariantId, N'): ', COUNT(*),
       N' dòng InventoryHistories (', STRING_AGG(CAST(h.TransactionType AS nvarchar(max)), N','), N') — xoá theo cascade cùng dòng tồn biến thể')
FROM dbo.InventoryHistories h JOIN dbo.Inventories i ON i.Id = h.InventoryId
WHERE i.VariantId IS NOT NULL
GROUP BY i.Id, i.VariantId ORDER BY i.Id;

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'CART_VARIANT', 1, 0, CONCAT(N'ShoppingCartItems.Id ', Id, N' (giỏ ', ShoppingCartId, N', sản phẩm ', ProductId, N', biến thể ', VariantId, N') — mất VariantId')
FROM dbo.ShoppingCartItems WHERE VariantId IS NOT NULL ORDER BY Id;

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'ORDERITEM_VARIANT', 1, 0, CONCAT(N'OrderItems.Id ', Id, N' (đơn ', OrderId, N', biến thể ', VariantId, N') — mất VariantId')
FROM dbo.OrderItems WHERE VariantId IS NOT NULL ORDER BY Id;

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'ORDERITEM_SNAPSHOT', 1, 0, CONCAT(N'OrderItems.Id ', Id, N' (đơn ', OrderId, N'): snapshot ',
       CONCAT_WS(N', ', CASE WHEN VariantName IS NOT NULL THEN N'VariantName' END, CASE WHEN ListPrice IS NOT NULL THEN N'ListPrice' END),
       N' do API mới ghi — mất khi xoá cột')
FROM dbo.OrderItems WHERE VariantName IS NOT NULL OR ListPrice IS NOT NULL ORDER BY Id;

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'ORDER_IDEMPOTENCY', 1, 0, CONCAT(N'Orders.Id ', Id, N' (', OrderNumber, N') có IdempotencyKey — đơn tạo bằng API mới, mất khoá chống trùng')
FROM dbo.Orders WHERE IdempotencyKey IS NOT NULL ORDER BY Id;

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'PRODUCT_FEATURED', 1, 0, CONCAT(N'Sản phẩm Id ', Id, N' (', Slug, N'): IsFeatured = 1 — mất khi xoá cột')
FROM dbo.Products WHERE IsFeatured = 1 ORDER BY Id;

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'ATTR_CHANGED', 1, 0, CONCAT(N'Thuộc tính Id ', a.Id, N' (', a.Slug, N'): ',
       CASE WHEN a.Id <= @MaxAttr THEN N'có từ trước 21, nay DataType/Unit/Description/Min/Max khác mặc định — mất khi xoá cột'
            ELSE N'21 tạo, đã sửa so với thiết kế — mất khi gỡ' END)
FROM dbo.ProductAttributes a LEFT JOIN #rb_attrs d ON d.Slug = a.Slug
WHERE (a.Id <= @MaxAttr AND (a.DataType <> 'Option' OR a.Unit IS NOT NULL OR a.Description IS NOT NULL OR a.MinValue IS NOT NULL OR a.MaxValue IS NOT NULL))
   OR (a.Id > @MaxAttr AND d.Slug IS NOT NULL AND d.Legacy = 0
       AND (a.Name COLLATE Latin1_General_BIN2 <> d.Name COLLATE Latin1_General_BIN2 OR a.DataType <> d.DataType
            OR ISNULL(a.Unit, N'') COLLATE Latin1_General_BIN2 <> ISNULL(d.Unit, N'') COLLATE Latin1_General_BIN2
            OR ISNULL(a.MinValue, -1) <> ISNULL(d.MinValue, -1) OR ISNULL(a.MaxValue, -1) <> ISNULL(d.MaxValue, -1)
            OR a.Description IS NOT NULL OR a.IsActive <> 1))
ORDER BY a.Id;

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'ATTR_NEW', CASE WHEN a.DataType <> 'Option' OR a.Unit IS NOT NULL OR a.Description IS NOT NULL OR a.MinValue IS NOT NULL OR a.MaxValue IS NOT NULL THEN 1 ELSE 0 END, 0,
       CONCAT(N'Thuộc tính Id ', a.Id, N' (', a.Slug, N', ', a.DataType, N') tạo sau 21 — giữ lại, mất DataType/Unit/...')
FROM dbo.ProductAttributes a
WHERE a.Id > @MaxAttr AND NOT EXISTS (SELECT 1 FROM #rb_attrs d WHERE d.Slug = a.Slug AND d.Legacy = 0)
ORDER BY a.Id;

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'PAV_21_IN_USE', 1, 0, CONCAT(N'Giá trị Id ', v.Id, N' (', a.Slug, N' = ', v.Value, N') do 21 tạo đang gắn ', COUNT(*), N' biến thể — giữ lại (kèm thuộc tính)')
FROM dbo.ProductAttributeValues v JOIN dbo.ProductAttributes a ON a.Id = v.AttributeId
JOIN #rb_vals d ON d.AttrSlug = a.Slug AND d.Value = v.Value
JOIN dbo.ProductVariantValueMap m ON m.AttributeValueId = v.Id
WHERE v.Id > @MaxPav
GROUP BY v.Id, a.Slug, v.Value ORDER BY v.Id;

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'PAV_NEW', 0, 0, CONCAT(N'Giá trị Id ', v.Id, N' (', a.Slug, N' = ', v.Value, ISNULL(N', slug ' + v.Slug, N''), N') tạo sau 21 — giữ lại, mất Slug')
FROM dbo.ProductAttributeValues v JOIN dbo.ProductAttributes a ON a.Id = v.AttributeId
WHERE v.Id > @MaxPav AND NOT EXISTS (SELECT 1 FROM #rb_vals d WHERE d.AttrSlug = a.Slug AND d.Value = v.Value)
ORDER BY v.Id;

DECLARE @flipOk int = (SELECT COUNT(*) FROM dbo.InventoryHistories h
                       WHERE h.TransactionType = N'Sale' AND h.Quantity < 0
                         AND EXISTS (SELECT 1 FROM #rb_flip r WHERE h.Id BETWEEN r.lo AND r.hi));
IF @flipOk <> @FlipCnt
    INSERT #rb_issue (Code, Blocking, Hard, Detail)
    VALUES ('SALE_FLIP_DRIFT', 1, 0, CONCAT(N'21 đã đổi dấu ', @FlipCnt, N' dòng Sale nhưng chỉ còn ', @flipOk,
            N' dòng (Sale, âm) đúng Id — phần còn lại đã bị xoá/sửa sau 21, không khôi phục được'));

INSERT #rb_issue (Code, Blocking, Hard, Detail)
SELECT 'HIST_AFTER_21', 0, 0, CONCAT(COUNT(*), N' dòng InventoryHistories ghi sau 21 (Id > ', @MaxHist, N') trên dòng tồn cấp sản phẩm — giữ nguyên')
FROM dbo.InventoryHistories h JOIN dbo.Inventories i ON i.Id = h.InventoryId
WHERE h.Id > @MaxHist AND i.VariantId IS NULL
HAVING COUNT(*) > 0;

DECLARE @hard int = (SELECT COUNT(*) FROM #rb_issue WHERE Hard = 1);
DECLARE @blocking int = (SELECT COUNT(*) FROM #rb_issue WHERE Blocking = 1 AND Hard = 0);
DECLARE @warnings int = (SELECT COUNT(*) FROM #rb_issue WHERE Blocking = 0);

PRINT N'';
PRINT N'--- KIỂM TRA DỮ LIỆU MỚI: ' + CAST(@hard AS nvarchar(10)) + N' lỗi không thể ép, ' + CAST(@blocking AS nvarchar(10))
    + N' mục chặn (Force=1 để vẫn gỡ), ' + CAST(@warnings AS nvarchar(10)) + N' ghi chú ---';
IF EXISTS (SELECT 1 FROM #rb_issue)
BEGIN
    SELECT Code, Hard, Blocking, Total = COUNT(*) FROM #rb_issue GROUP BY Code, Hard, Blocking ORDER BY Hard DESC, Blocking DESC, Code;
    SELECT Code, Detail FROM (SELECT Code, Hard, Blocking, Seq, Detail, rn = ROW_NUMBER() OVER (PARTITION BY Code ORDER BY Seq) FROM #rb_issue) x
    WHERE rn <= CASE WHEN @Force = 1 THEN 200 ELSE 30 END ORDER BY Hard DESC, Blocking DESC, Code, Seq;
END

-- Những gì biến mất cùng schema (luôn in; Force=1 thì đây là phần mất thêm ngoài dữ liệu cấu hình 21)
PRINT N'';
PRINT N'--- DỮ LIỆU SẼ BỊ XOÁ / ĐƯA VỀ CŨ ---';
SELECT Item, [Rows] FROM (VALUES
  (1,  N'ProductGroups (bảng bị xoá)', (SELECT COUNT(*) FROM dbo.ProductGroups)),
  (2,  N'CategoryAttributes (bảng bị xoá)', (SELECT COUNT(*) FROM dbo.CategoryAttributes)),
  (3,  N'ProductSpecValues (bảng bị xoá)', (SELECT COUNT(*) FROM dbo.ProductSpecValues)),
  (4,  N'Categories.GroupId có giá trị (cột bị xoá)', (SELECT COUNT(*) FROM dbo.Categories WHERE GroupId IS NOT NULL)),
  (5,  N'Products.IsFeatured = 1 (cột bị xoá)', (SELECT COUNT(*) FROM dbo.Products WHERE IsFeatured = 1)),
  (6,  N'ProductAttributes có DataType<>Option/Unit/Description/Min/Max', (SELECT COUNT(*) FROM dbo.ProductAttributes WHERE DataType <> 'Option' OR Unit IS NOT NULL OR Description IS NOT NULL OR MinValue IS NOT NULL OR MaxValue IS NOT NULL)),
  (7,  N'ProductAttributeValues.Slug có giá trị (cột bị xoá)', (SELECT COUNT(*) FROM dbo.ProductAttributeValues WHERE Slug IS NOT NULL)),
  (8,  N'ProductVariants dùng Name/ImageId/IsDefault/DisplayOrder/UpdatedAt', (SELECT COUNT(*) FROM dbo.ProductVariants WHERE Name IS NOT NULL OR ImageId IS NOT NULL OR IsDefault = 1 OR DisplayOrder <> 0 OR UpdatedAt IS NOT NULL)),
  (9,  N'Inventories theo biến thể (xoá; tồn chép về StockQuantity)', (SELECT COUNT(*) FROM dbo.Inventories WHERE VariantId IS NOT NULL)),
  (10, N'InventoryHistories trên dòng tồn biến thể (xoá theo cascade)', (SELECT COUNT(*) FROM dbo.InventoryHistories h JOIN dbo.Inventories i ON i.Id = h.InventoryId WHERE i.VariantId IS NOT NULL)),
  (11, N'InventoryHistories Sale đổi lại âm → dương (đúng Id 21 ghi)', @flipOk),
  (12, N'ShoppingCartItems.VariantId có giá trị', (SELECT COUNT(*) FROM dbo.ShoppingCartItems WHERE VariantId IS NOT NULL)),
  (13, N'OrderItems.VariantId có giá trị', (SELECT COUNT(*) FROM dbo.OrderItems WHERE VariantId IS NOT NULL)),
  (14, N'OrderItems.ProductName có giá trị (21 điền từ Products.Name)', (SELECT COUNT(*) FROM dbo.OrderItems WHERE ProductName IS NOT NULL)),
  (15, N'OrderItems.VariantName/ListPrice có giá trị', (SELECT COUNT(*) FROM dbo.OrderItems WHERE VariantName IS NOT NULL OR ListPrice IS NOT NULL)),
  (16, N'Orders.IdempotencyKey có giá trị', (SELECT COUNT(*) FROM dbo.Orders WHERE IdempotencyKey IS NOT NULL)),
  (17, N'Danh mục gốc 21 tạo sẽ xoá (không sản phẩm, không danh mục con)',
       (SELECT COUNT(*) FROM dbo.Categories c WHERE c.Id > @MaxCat AND c.CreatedBy = N'21_catalog_multigroup' AND c.ParentId IS NULL
          AND c.Slug IN (SELECT Slug FROM #rb_roots)
          AND NOT EXISTS (SELECT 1 FROM dbo.Products p WHERE p.CategoryId = c.Id) AND NOT EXISTS (SELECT 1 FROM dbo.Categories x WHERE x.ParentId = c.Id))),
  (18, N'Giá trị thuộc tính 21 tạo sẽ xoá (không gắn biến thể)',
       (SELECT COUNT(*) FROM dbo.ProductAttributeValues v JOIN dbo.ProductAttributes a ON a.Id = v.AttributeId
          JOIN #rb_vals d ON d.AttrSlug = a.Slug AND d.Value = v.Value
        WHERE v.Id > @MaxPav AND NOT EXISTS (SELECT 1 FROM dbo.ProductVariantValueMap m WHERE m.AttributeValueId = v.Id)))
) x(Ord, Item, [Rows]) ORDER BY Ord;

IF @hard > 0
    THROW 52210, N'21-rollback: có lỗi KHÔNG THỂ ép (Hard = 1, xem danh sách ở trên). Sửa tay rồi chạy lại — DB KHÔNG thay đổi.', 1;
IF @blocking > 0 AND @Force = 0
BEGIN
    DECLARE @bm nvarchar(600) = N'21-rollback: ' + CAST(@blocking AS nvarchar(10))
        + N' mục dữ liệu mới phụ thuộc bản nâng cấp (xem danh sách ở trên). Từ chối gỡ với Force=0 — DB KHÔNG thay đổi. '
        + N'Xử lý các mục đó, hoặc chạy lại với -v Force=1 nếu chấp nhận mất đúng phần đã liệt kê.';
    THROW 52211, @bm, 1;
END
IF @blocking > 0
    PRINT N'FORCE=1: vẫn gỡ — ' + CAST(@blocking AS nvarchar(10)) + N' mục ở trên (Blocking = 1) sẽ MẤT hoặc không khôi phục được.';

BEGIN TRANSACTION;
EXEC sp_set_session_context N'mg21rb.step', 2;
PRINT N'';
PRINT N'BEGIN TRANSACTION — bước 1-2/5 xong (kiểm tra).';
GO

/* =====================================================================
   Bước 3 — đưa dữ liệu kho về như cũ
   ===================================================================== */
IF @@TRANCOUNT <> 1 OR ISNULL(CAST(SESSION_CONTEXT(N'mg21rb.step') AS int), 0) <> 2
BEGIN
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    RAISERROR(N'21-rollback: bước trước chưa hoàn tất — đã ROLLBACK, dừng. DB không thay đổi.', 16, 1);
    SET NOEXEC ON;
END
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @MaxInv int = (SELECT MaxInventoryIdBefore FROM #rb_ctx), @n int, @hist int;
PRINT N'';
PRINT N'--- BƯỚC 3: DỮ LIỆU KHO ---';

/* 3.1 Sale: chỉ đúng các Id 21 đã đổi dấu */
UPDATE h SET Quantity = -h.Quantity
FROM dbo.InventoryHistories h
WHERE h.TransactionType = N'Sale' AND h.Quantity < 0
  AND EXISTS (SELECT 1 FROM #rb_flip r WHERE h.Id BETWEEN r.lo AND r.hi);
SET @n = @@ROWCOUNT;
UPDATE #rb_ctx SET SaleRestored = @n;
INSERT #rb_log (Step, Rows, Note) VALUES (N'InventoryHistories Sale âm → dương (Id 21 ghi lại)', @n, NULL);
PRINT N'  InventoryHistories ''Sale'' đổi lại âm → dương: ' + CAST(@n AS nvarchar(10));

/* 3.2 Tồn biến thể: Inventories là nguồn sự thật → chép về ProductVariants.StockQuantity */
UPDATE v SET StockQuantity = i.CurrentStock
FROM dbo.ProductVariants v JOIN dbo.Inventories i ON i.VariantId = v.Id
WHERE i.Id > @MaxInv AND v.StockQuantity <> i.CurrentStock;
SET @n = @@ROWCOUNT;
INSERT #rb_log (Step, Rows, Note) VALUES (N'ProductVariants.StockQuantity lấy từ Inventories', @n, N'chỉ dòng lệch');
PRINT N'  ProductVariants.StockQuantity cập nhật từ dòng tồn biến thể: ' + CAST(@n AS nvarchar(10));

/* 3.3 Xoá dòng tồn theo biến thể (lịch sử gắn dòng đó xoá theo cascade) */
SET @hist = (SELECT COUNT(*) FROM dbo.InventoryHistories h JOIN dbo.Inventories i ON i.Id = h.InventoryId
             WHERE i.VariantId IS NOT NULL AND i.Id > @MaxInv);
DELETE FROM dbo.Inventories WHERE VariantId IS NOT NULL AND Id > @MaxInv;
SET @n = @@ROWCOUNT;
INSERT #rb_log (Step, Rows, Note) VALUES (N'Inventories theo biến thể đã xoá', @n, CONCAT(@hist, N' dòng InventoryHistories xoá theo cascade'));
PRINT N'  Inventories theo biến thể xoá: ' + CAST(@n AS nvarchar(10)) + N' (lịch sử cascade: ' + CAST(@hist AS nvarchar(10)) + N')';
IF EXISTS (SELECT 1 FROM dbo.Inventories WHERE VariantId IS NOT NULL)
    THROW 52230, N'21-rollback: còn dòng Inventories có VariantId — ROLLBACK.', 1;

EXEC sp_set_session_context N'mg21rb.step', 3;
GO

/* =====================================================================
   Bước 4 — xoá index/FK/CHECK/bảng mới, dữ liệu cấu hình 21, rồi cột mới
   ===================================================================== */
IF @@TRANCOUNT <> 1 OR ISNULL(CAST(SESSION_CONTEXT(N'mg21rb.step') AS int), 0) <> 3
BEGIN
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    RAISERROR(N'21-rollback: bước trước chưa hoàn tất — đã ROLLBACK, dừng. DB không thay đổi.', 16, 1);
    SET NOEXEC ON;
END
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @MaxCat int, @MaxAttr int, @MaxPav int;
SELECT @MaxCat = MaxCategoryIdBefore, @MaxAttr = MaxAttributeIdBefore, @MaxPav = MaxAttributeValueIdBefore FROM #rb_ctx;
DECLARE @seq int, @kind varchar(10), @tbl sysname, @name sysname, @sql nvarchar(max), @df sysname, @n int, @dropped int = 0, @msg nvarchar(max);

PRINT N'';
PRINT N'--- BƯỚC 4: SCHEMA ---';
EXEC #rb_ddl_state;
DECLARE ddl1 CURSOR LOCAL FAST_FORWARD FOR
    SELECT Seq, Kind, Tbl, Name FROM #rb_ddl WHERE Phase = 1 AND Present = 1 ORDER BY Seq;
OPEN ddl1;
FETCH NEXT FROM ddl1 INTO @seq, @kind, @tbl, @name;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql = CASE @kind
        WHEN 'INDEX' THEN N'DROP INDEX ' + QUOTENAME(@name) + N' ON [dbo].' + QUOTENAME(@tbl) + N';'
        WHEN 'TABLE' THEN N'DROP TABLE [dbo].' + QUOTENAME(@tbl) + N';'
        ELSE N'ALTER TABLE [dbo].' + QUOTENAME(@tbl) + N' DROP CONSTRAINT ' + QUOTENAME(@name) + N';' END;
    PRINT N'  - ' + @kind + N' ' + @tbl + CASE WHEN @kind = 'TABLE' THEN N'' ELSE N'.' + @name END;
    EXEC sp_executesql @sql;
    SET @dropped += 1;
    FETCH NEXT FROM ddl1 INTO @seq, @kind, @tbl, @name;
END
CLOSE ddl1;
DEALLOCATE ddl1;
INSERT #rb_log (Step, Rows, Note) VALUES (N'Index/FK/CHECK/bảng mới đã xoá', @dropped, NULL);

/* Dữ liệu cấu hình 21 tạo — chỉ khi không còn ai dùng */
DECLARE @delCats TABLE (Id int, Slug varchar(200));
DELETE c OUTPUT deleted.Id, deleted.Slug INTO @delCats
FROM dbo.Categories c
WHERE c.Id > @MaxCat AND c.CreatedBy = N'21_catalog_multigroup' AND c.ParentId IS NULL
  AND c.Slug IN (SELECT Slug FROM #rb_roots)
  AND NOT EXISTS (SELECT 1 FROM dbo.Products p WHERE p.CategoryId = c.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.Categories x WHERE x.ParentId = c.Id);
SET @n = (SELECT COUNT(*) FROM @delCats);
INSERT #rb_log (Step, Rows, Note) VALUES (N'Danh mục gốc 21 tạo đã xoá', @n, (SELECT STRING_AGG(Slug, ', ') FROM @delCats));
SET @msg = N'  Danh mục gốc 21 tạo: xoá ' + CAST(@n AS nvarchar(10)) + ISNULL(N' (' + (SELECT STRING_AGG(Slug, ', ') FROM @delCats) + N')', N'');
PRINT @msg;

DELETE v
FROM dbo.ProductAttributeValues v
JOIN dbo.ProductAttributes a ON a.Id = v.AttributeId
JOIN #rb_vals d ON d.AttrSlug = a.Slug AND d.Value = v.Value
WHERE v.Id > @MaxPav AND NOT EXISTS (SELECT 1 FROM dbo.ProductVariantValueMap m WHERE m.AttributeValueId = v.Id);
SET @n = @@ROWCOUNT;
INSERT #rb_log (Step, Rows, Note) VALUES (N'Giá trị thuộc tính 21 tạo đã xoá', @n, NULL);
PRINT N'  Giá trị thuộc tính 21 tạo: xoá ' + CAST(@n AS nvarchar(10));

DECLARE @delAttrs TABLE (Id int, Slug varchar(80));
DELETE a OUTPUT deleted.Id, deleted.Slug INTO @delAttrs
FROM dbo.ProductAttributes a
JOIN #rb_attrs d ON d.Slug = a.Slug AND d.Legacy = 0
WHERE a.Id > @MaxAttr AND NOT EXISTS (SELECT 1 FROM dbo.ProductAttributeValues v WHERE v.AttributeId = a.Id);
SET @n = (SELECT COUNT(*) FROM @delAttrs);
INSERT #rb_log (Step, Rows, Note) VALUES (N'Thuộc tính 21 tạo đã xoá', @n, NULL);
PRINT N'  Thuộc tính 21 tạo: xoá ' + CAST(@n AS nvarchar(10));

/* Cột mới: xoá DEFAULT constraint (tên hệ thống) trước */
SET @dropped = 0;
DECLARE ddl2 CURSOR LOCAL FAST_FORWARD FOR
    SELECT Seq, Tbl, Name FROM #rb_ddl WHERE Phase = 2 AND Present = 1 ORDER BY Seq;
OPEN ddl2;
FETCH NEXT FROM ddl2 INTO @seq, @tbl, @name;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @df = (SELECT dc.name FROM sys.default_constraints dc
               JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
               WHERE dc.parent_object_id = OBJECT_ID(N'dbo.' + @tbl) AND c.name = @name);
    IF @df IS NOT NULL
    BEGIN
        SET @sql = N'ALTER TABLE [dbo].' + QUOTENAME(@tbl) + N' DROP CONSTRAINT ' + QUOTENAME(@df) + N';';
        EXEC sp_executesql @sql;
    END
    SET @sql = N'ALTER TABLE [dbo].' + QUOTENAME(@tbl) + N' DROP COLUMN ' + QUOTENAME(@name) + N';';
    PRINT N'  - COLUMN ' + @tbl + N'.' + @name + ISNULL(N'   (DEFAULT ' + @df + N')', N'');
    EXEC sp_executesql @sql;
    SET @dropped += 1;
    FETCH NEXT FROM ddl2 INTO @seq, @tbl, @name;
END
CLOSE ddl2;
DEALLOCATE ddl2;
INSERT #rb_log (Step, Rows, Note) VALUES (N'Cột mới đã xoá', @dropped, NULL);

EXEC sp_set_session_context N'mg21rb.step', 4;
GO

/* =====================================================================
   Bước 5 — hậu kiểm, COMMIT (apply) hoặc ROLLBACK (dryrun)
   ===================================================================== */
IF @@TRANCOUNT <> 1 OR ISNULL(CAST(SESSION_CONTEXT(N'mg21rb.step') AS int), 0) <> 4
BEGIN
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    RAISERROR(N'21-rollback: bước trước chưa hoàn tất — đã ROLLBACK, dừng. DB không thay đổi.', 16, 1);
    SET NOEXEC ON;
END
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @Mode nvarchar(10), @Force bit, @FlipCnt int, @Restored int;
SELECT @Mode = Mode, @Force = Force, @FlipCnt = SaleFlippedCount, @Restored = SaleRestored FROM #rb_ctx;

PRINT N'';
PRINT N'--- SỐ LIỆU SAU (trong transaction) ---';
EXEC #rb_report N'SAU';
PRINT N'';
PRINT N'--- TÓM TẮT THAY ĐỔI ---';
SELECT Step, Rows, Note FROM #rb_log ORDER BY Seq;

EXEC #rb_ddl_state;
IF EXISTS (SELECT 1 FROM #rb_ddl WHERE Present = 1)
BEGIN
    SELECT Seq, Kind, [Table] = Tbl, Name FROM #rb_ddl WHERE Present = 1;
    THROW 52250, N'21-rollback: hậu kiểm — còn đối tượng của 21 (xem trên). ROLLBACK.', 1;
END
IF EXISTS (SELECT 1 FROM sys.extended_properties WHERE name LIKE N'ELS21[_]%')
    THROW 52251, N'21-rollback: hậu kiểm — còn extended property ELS21_*. ROLLBACK.', 1;
IF EXISTS (SELECT 1 FROM #rb_snap b JOIN #rb_snap a ON b.Phase = N'TRƯỚC' AND a.Phase = N'SAU'
           WHERE b.Products <> a.Products OR ISNULL(b.FpProducts, 0) <> ISNULL(a.FpProducts, 0)
              OR b.Variants <> a.Variants OR ISNULL(b.FpOrderItems, 0) <> ISNULL(a.FpOrderItems, 0)
              OR a.Tables <> b.Tables - 3)
    THROW 52252, N'21-rollback: hậu kiểm — sản phẩm/biến thể/đơn hoặc số bảng khác dự kiến. ROLLBACK.', 1;
IF @Force = 0 AND @Restored <> @FlipCnt
    THROW 52253, N'21-rollback: hậu kiểm — số dòng Sale đổi lại khác số 21 đã ghi. ROLLBACK.', 1;
PRINT N'Hậu kiểm: OK (không còn bảng/cột/index/FK/CHECK/dấu của 21; sản phẩm, biến thể, dòng đơn không đổi).';

IF @Mode = N'apply'
BEGIN
    COMMIT TRANSACTION;
    EXEC sp_set_session_context N'mg21rb.step', 5;
    PRINT N'';
    PRINT N'APPLY: đã COMMIT. Schema đã về như trước 21. Nhớ chạy API bản CŨ (API mới cần các cột vừa xoá).';
END
ELSE
BEGIN
    ROLLBACK TRANSACTION;
    EXEC sp_set_session_context N'mg21rb.step', 5;
    PRINT N'';
    PRINT N'DRY-RUN: đã ROLLBACK. Kiểm tra lại DB sau rollback:';
    EXEC #rb_report N'SAU ROLLBACK';
    EXEC #rb_ddl_state;
    IF EXISTS (SELECT 1 FROM #rb_ddl WHERE Present = 0)
        THROW 52260, N'21-rollback: DRY-RUN — sau ROLLBACK thiếu đối tượng của 21!', 1;
    IF EXISTS (SELECT 1 FROM #rb_snap b JOIN #rb_snap a ON b.Phase = N'TRƯỚC' AND a.Phase = N'SAU ROLLBACK'
               WHERE b.Tables <> a.Tables OR b.Columns <> a.Columns OR b.Indexes <> a.Indexes OR b.FKs <> a.FKs
                  OR b.Checks <> a.Checks OR b.Defaults <> a.Defaults OR b.ExtProps <> a.ExtProps
                  OR b.Products <> a.Products OR b.Categories <> a.Categories OR b.Attributes <> a.Attributes
                  OR b.AttributeValues <> a.AttributeValues OR b.Variants <> a.Variants OR b.Inventories <> a.Inventories
                  OR b.Histories <> a.Histories OR b.SaleNeg <> a.SaleNeg OR b.SalePos <> a.SalePos
                  OR ISNULL(b.FpProducts, 0) <> ISNULL(a.FpProducts, 0) OR ISNULL(b.FpCategories, 0) <> ISNULL(a.FpCategories, 0)
                  OR ISNULL(b.FpVariants, 0) <> ISNULL(a.FpVariants, 0) OR ISNULL(b.FpInventories, 0) <> ISNULL(a.FpInventories, 0)
                  OR ISNULL(b.FpHistories, 0) <> ISNULL(a.FpHistories, 0) OR ISNULL(b.FpAttributes, 0) <> ISNULL(a.FpAttributes, 0)
                  OR ISNULL(b.FpOrderItems, 0) <> ISNULL(a.FpOrderItems, 0))
        THROW 52261, N'21-rollback: DRY-RUN — DB sau ROLLBACK khác trước khi chạy!', 1;
    PRINT N'DRY-RUN: DB giống hệt trước khi chạy (schema, số dòng, fingerprint). Chạy lại với -v Mode=apply để gỡ.';
END
GO
