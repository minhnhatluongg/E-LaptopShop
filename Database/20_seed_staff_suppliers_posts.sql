/* =====================================================================
   20_seed_staff_suppliers_posts.sql — dữ liệu demo cho kho, phân quyền và blog
   ---------------------------------------------------------------------
   Tạo:
     1. Nhân viên mới (mật khẩu Test@123):
          it@elaptopshop.com        — IT / Quản trị hệ thống
          kiemkho@elaptopshop.com   — Kiểm kho (đếm và gửi phiếu, không tự cân bằng kho)
          noidung@elaptopshop.com   — Nhập liệu / Nội dung (sản phẩm, banner, viết blog)
     2. Vị trí kệ cho tồn kho: "Kho HN - A01-2" (A gaming, B ultrabook, C notebook,
        D 2-in-1, E workstation, F khác)
     3. Nhà cung cấp (tên hư cấu, email @example.com)
     4. Phiếu nhập hàng:
          - đổi các lần "Nhập hàng bổ sung từ nhà cung cấp" của 18 thành phiếu đã nhận đủ
            (lịch sử kho trỏ về phiếu), vài phiếu đóng thiếu hàng, một phiếu đã huỷ
          - 3 phiếu đang mở cho hàng sắp hết: 1 nhận một phần (trễ hạn), 2 chờ giao
     5. Phiếu kiểm kho: 1 đã duyệt (đã cân bằng kho), 1 chờ duyệt, 1 đang đếm
     6. Bài viết blog giới thiệu web: 6 đã đăng, 1 chờ duyệt, 1 nháp
     7. Nhật ký thao tác (AuditLogs) cho các việc trên

   Chạy sau 18_seed_users_orders.sql và 19_rbac_stocktake.sql (hoặc 00_schema_full.sql mới).
   Chạy lại an toàn: phần nào đã có dữ liệu thì bỏ qua.
   Thời gian lưu UTC; giờ hành chính tính theo giờ Việt Nam (UTC+7).
   ===================================================================== */
SET NOCOUNT ON;

-- Kiểm tra trong batch riêng: thiếu cột Posts.Category/IsFeatured làm batch chính lỗi biên dịch
-- (Msg 207) trước khi kịp chạy các dòng kiểm tra bên dưới. sqlcmd -b dừng ngay tại lỗi này.
IF OBJECT_ID(N'dbo.StocktakeSessions', N'U') IS NULL
   OR COL_LENGTH(N'dbo.Posts', N'IsFeatured') IS NULL OR COL_LENGTH(N'dbo.Posts', N'Category') IS NULL
    THROW 50020, N'Thiếu bảng kiểm kho hoặc cột Posts.Category/IsFeatured. Chạy 19_rbac_stocktake.sql trước.', 1;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID(N'dbo.StocktakeSessions', N'U') IS NULL
   OR COL_LENGTH(N'dbo.Posts', N'IsFeatured') IS NULL OR COL_LENGTH(N'dbo.Posts', N'Category') IS NULL
    THROW 50020, N'Thiếu bảng kiểm kho hoặc cột Posts.Category/IsFeatured. Chạy 19_rbac_stocktake.sql trước.', 1;
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Code = N'STOCK_AUDITOR') OR NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Code = N'IT')
    THROW 50021, N'Thiếu vai trò IT / STOCK_AUDITOR. Chạy 19_rbac_stocktake.sql trước.', 1;
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = N'warehouse@elaptopshop.com')
    THROW 50022, N'Chưa có tài khoản nhân viên. Chạy 18_seed_users_orders.sql trước.', 1;

-- PBKDF2-HMACSHA256, 10000 vòng — đúng định dạng PasswordHasher của API. Mật khẩu: Test@123
DECLARE @Pwd nvarchar(255) = N'PBKDF2:HMACSHA256:10000:/NU5N3FCq1uE68wOQF6w/H+NHajUUlHKbgWDY8xMw5Ip5wWOsF1RxqW15z7abryJ';
DECLARE @Now datetime = DATEADD(MILLISECOND, -DATEPART(MILLISECOND, GETUTCDATE()), GETUTCDATE());
DECLARE @TodayVN date = CAST(DATEADD(HOUR, 7, @Now) AS date);
DECLARE @Msg nvarchar(400);

BEGIN TRANSACTION;

/* ---------------------------------------------------------------------
   1. Nhân viên
   --------------------------------------------------------------------- */
DECLARE @Staff TABLE (Email nvarchar(100), FirstName nvarchar(50), LastName nvarchar(50), RoleCode nvarchar(50),
                      Phone nvarchar(20), Gender nvarchar(10), Dob date, DaysAgo int);
INSERT @Staff VALUES
 (N'it@elaptopshop.com',      N'Đỗ Minh',     N'Khang', N'IT',            N'0912345670', N'Male',   '1995-06-18', 470),
 (N'kiemkho@elaptopshop.com', N'Nguyễn Thị',  N'Lan',   N'STOCK_AUDITOR', N'0938765412', N'Female', '1997-03-09', 300),
 (N'noidung@elaptopshop.com', N'Hoàng Gia',   N'Huy',   N'MODERATOR',     N'0965432187', N'Male',   '1999-12-01', 260);

INSERT dbo.Users (FirstName, LastName, Email, PasswordHash, Phone, RoleId, IsActive, EmailConfirmed, Gender, DateOfBirth,
                  CreatedAt, LastLoginAt, LoginAttempts, IsLocked, CreatedBy)
SELECT s.FirstName, s.LastName, s.Email, @Pwd, s.Phone, r.Id, 1, 1, s.Gender, s.Dob,
       DATEADD(DAY, -s.DaysAgo, @Now), DATEADD(MINUTE, -CAST(ABS(CHECKSUM(NEWID()) % 1500) AS int), @Now), 0, 0, N'seed'
FROM @Staff s JOIN dbo.Roles r ON r.Code = s.RoleCode
WHERE NOT EXISTS (SELECT 1 FROM dbo.Users u WHERE u.Email = s.Email)
ORDER BY s.DaysAgo DESC;
DECLARE @NewStaff int = @@ROWCOUNT;

DECLARE @AdminId int     = (SELECT Id FROM dbo.Users WHERE Email = N'admin@elaptopshop.com');
DECLARE @ManagerId int   = ISNULL((SELECT Id FROM dbo.Users WHERE Email = N'manager@elaptopshop.com'), @AdminId);
DECLARE @WarehouseId int = (SELECT Id FROM dbo.Users WHERE Email = N'warehouse@elaptopshop.com');
DECLARE @AuditorId int   = (SELECT Id FROM dbo.Users WHERE Email = N'kiemkho@elaptopshop.com');
DECLARE @ContentId int   = (SELECT Id FROM dbo.Users WHERE Email = N'noidung@elaptopshop.com');
DECLARE @ITId int        = (SELECT Id FROM dbo.Users WHERE Email = N'it@elaptopshop.com');

-- Tên hiển thị giống StockLedger.ActorNameAsync: FirstName + ' ' + LastName
DECLARE @WarehouseName nvarchar(100) = (SELECT LTRIM(RTRIM(FirstName + N' ' + LastName)) FROM dbo.Users WHERE Id = @WarehouseId);
DECLARE @ManagerName nvarchar(100)   = (SELECT LTRIM(RTRIM(FirstName + N' ' + LastName)) FROM dbo.Users WHERE Id = @ManagerId);

IF @NewStaff > 0
    INSERT dbo.AuditLogs (UserId, EntityName, EntityId, Action, NewValues, CreatedAt)
    SELECT ISNULL(@ITId, @AdminId), N'User', CAST(u.Id AS nvarchar(50)), N'CREATE',
           N'{"email":"' + u.Email + N'","roleId":' + CAST(u.RoleId AS nvarchar(10)) + N'}', u.CreatedAt
    FROM dbo.Users u WHERE u.Email IN (SELECT Email FROM @Staff) AND u.Email <> N'it@elaptopshop.com';

/* ---------------------------------------------------------------------
   2. Vị trí kệ trong kho
   --------------------------------------------------------------------- */
;WITH x AS (
    SELECT inv.Id, z.Zone, rn = ROW_NUMBER() OVER (PARTITION BY z.Zone ORDER BY p.Id) - 1
    FROM dbo.Inventories inv
    JOIN dbo.Products p ON p.Id = inv.ProductId
    LEFT JOIN dbo.Categories c ON c.Id = p.CategoryId
    CROSS APPLY (SELECT Zone = CASE c.Slug WHEN 'gaming' THEN 'A' WHEN 'ultrabook' THEN 'B' WHEN 'notebook' THEN 'C'
                                           WHEN '2-in-1-convertible' THEN 'D' WHEN 'workstation' THEN 'E' ELSE 'F' END) z
    WHERE inv.Location IS NULL OR LTRIM(RTRIM(inv.Location)) IN (N'', N'Kho HN', N'Kho Hà Nội'))
UPDATE inv SET Location = N'Kho HN - ' + x.Zone + RIGHT('0' + CAST(x.rn / 40 + 1 AS varchar(3)), 2)
                          + N'-' + CAST((x.rn % 40) / 10 + 1 AS varchar(2))
FROM dbo.Inventories inv JOIN x ON x.Id = inv.Id;

/* ---------------------------------------------------------------------
   3. Nhà cung cấp (tên hư cấu)
   --------------------------------------------------------------------- */
DECLARE @Sup TABLE (Code varchar(5), Name nvarchar(200), ContactName nvarchar(100), Email nvarchar(100), Phone nvarchar(20),
                    Address nvarchar(500), Website nvarchar(255), Notes nvarchar(1000), IsActive bit, DaysAgo int);
INSERT @Sup VALUES
 ('ML',  N'Công ty TNHH Phân phối Thiết bị số Minh Long', N'Trịnh Thu Hà',   N'sales.minhlong@example.com',  N'0909100201',
         N'Tầng 6, 12 Lê Văn Lương, Thanh Xuân, Hà Nội', N'https://minhlong.example.com',
         N'Phân phối Apple, Microsoft Surface. Công nợ 30 ngày, giao trong 3–4 ngày.', 1, 420),
 ('HPT', N'Công ty CP Công nghệ Hoàng Phát', N'Lý Quốc Thịnh', N'order.hoangphat@example.com', N'0909100202',
         N'45 Duy Tân, Cầu Giấy, Hà Nội', N'https://hoangphat.example.com',
         N'Dell, HP chính hãng. Đặt trước 15h giao hôm sau trong nội thành.', 1, 410),
 ('SV',  N'Công ty TNHH Thương mại Điện tử Sao Việt', N'Phan Minh Đức', N'kinhdoanh.saoviet@example.com', N'0909100203',
         N'88 Nguyễn Văn Linh, Long Biên, Hà Nội', NULL,
         N'Asus, Acer. Hỗ trợ đổi máy lỗi trong 7 ngày đầu.', 1, 400),
 ('TKN', N'Công ty CP Phân phối Tân Kỷ Nguyên', N'Bùi Thanh Tâm', N'po.tankynguyen@example.com', N'0909100204',
         N'Lô B2, KCN Quang Minh, Mê Linh, Hà Nội', N'https://tankynguyen.example.com',
         N'Lenovo, Huawei, Xiaomi. Chiết khấu 1% khi thanh toán ngay.', 1, 390),
 ('DD',  N'Công ty TNHH Gaming Gear Đại Dương', N'Vũ Hoàng Nam', N'sales.daiduong@example.com', N'0909100205',
         N'21 Tô Hiến Thành, Hai Bà Trưng, Hà Nội', NULL,
         N'Laptop gaming MSI, Razer và phụ kiện. Hàng hot cần đặt cọc 30%.', 1, 380),
 ('TH',  N'Công ty TNHH Xuất nhập khẩu Thiên Hà', N'Đặng Mỹ Linh', N'import.thienha@example.com', N'0909100206',
         N'156 Trần Duy Hưng, Cầu Giấy, Hà Nội', NULL,
         N'Các hãng còn lại (Chuwi, Toshiba, Vero...). Hàng nhập khẩu, giao 5–7 ngày.', 1, 370),
 ('BN',  N'Công ty TNHH Linh kiện Bắc Nam', N'Ngô Văn Bình', N'banhang.bacnam@example.com', N'0909100207',
         N'9 Phạm Văn Đồng, Bắc Từ Liêm, Hà Nội', NULL,
         N'Ngừng hợp tác: giao hàng trễ nhiều lần, tự ý tăng giá.', 0, 360);

INSERT dbo.Suppliers (Name, ContactName, Email, Phone, Address, Website, Notes, IsActive, CreatedAt, UpdatedAt)
SELECT s.Name, s.ContactName, s.Email, s.Phone, s.Address, s.Website, s.Notes, s.IsActive,
       DATEADD(DAY, -s.DaysAgo, @Now), CASE WHEN s.IsActive = 0 THEN DATEADD(DAY, -150, @Now) END
FROM @Sup s WHERE NOT EXISTS (SELECT 1 FROM dbo.Suppliers x WHERE x.Name = s.Name)
ORDER BY s.DaysAgo DESC;

DECLARE @SupMap TABLE (Code varchar(5) PRIMARY KEY, SupplierId int);
INSERT @SupMap SELECT s.Code, x.Id FROM @Sup s JOIN dbo.Suppliers x ON x.Name = s.Name;

/* ---------------------------------------------------------------------
   4. Phiếu nhập hàng
   --------------------------------------------------------------------- */
IF EXISTS (SELECT 1 FROM dbo.SupplierOrders)
    PRINT N'20_seed: đã có phiếu nhập hàng, bỏ qua phần phiếu nhập.';
ELSE
BEGIN
    -- Nhà cung cấp theo hãng
    SELECT inv.Id AS InvId, inv.ProductId, inv.CurrentStock, inv.MinimumStock, inv.ReorderPoint, inv.AverageCost, p.Price,
           SupplierId = (SELECT SupplierId FROM @SupMap WHERE Code =
               CASE b.Slug WHEN 'apple' THEN 'ML' WHEN 'microsoft' THEN 'ML'
                           WHEN 'dell' THEN 'HPT' WHEN 'hp' THEN 'HPT'
                           WHEN 'asus' THEN 'SV' WHEN 'acer' THEN 'SV'
                           WHEN 'lenovo' THEN 'TKN' WHEN 'huawei' THEN 'TKN' WHEN 'xiaomi' THEN 'TKN'
                           WHEN 'msi' THEN 'DD' WHEN 'razer' THEN 'DD' WHEN 'gigabyte' THEN 'DD'
                           ELSE 'TH' END)
    INTO #PS
    FROM dbo.Inventories inv
    JOIN dbo.Products p ON p.Id = inv.ProductId
    LEFT JOIN dbo.Brands b ON b.Id = p.BrandId;

    CREATE TABLE #PO (Tmp int IDENTITY PRIMARY KEY, Kind char(1), SupplierId int, GroupDay date NULL, RecvAt datetime NULL,
                      OrderDate datetime NULL, ExpectedDate datetime NULL, Status nvarchar(50), Notes nvarchar(1000) NULL,
                      CreatedBy nvarchar(100), UpdatedAt datetime NULL, PurchaseNumber nvarchar(50) NULL, PoId int NULL);
    CREATE TABLE #POI (Tmp int, ProductId int, InvId int, Quantity int, Received int, UnitCost decimal(18,2), rn int);

    -- 4a. Lần nhập bổ sung của 18 → phiếu đã nhận đủ (mỗi nhà cung cấp × ngày nhận một phiếu)
    SELECT h.Id AS HistId, ps.InvId, ps.ProductId, ps.SupplierId, h.Quantity, h.TransactionDate,
           UnitCost = CASE WHEN h.UnitCost > 0 THEN h.UnitCost ELSE ROUND(ps.Price * 0.82, -3) END,
           RecvDay = CAST(DATEADD(HOUR, 7, h.TransactionDate) AS date)
    INTO #R
    FROM dbo.InventoryHistories h JOIN #PS ps ON ps.InvId = h.InventoryId
    WHERE h.TransactionType = N'Purchase' AND h.ReferenceType IS NULL AND h.Quantity > 0
      AND h.Notes = N'Nhập hàng bổ sung từ nhà cung cấp';

    INSERT #PO (Kind, SupplierId, GroupDay, RecvAt, Status, CreatedBy)
    SELECT 'H', SupplierId, RecvDay, MIN(TransactionDate), N'Received', N''
    FROM #R GROUP BY SupplierId, RecvDay ORDER BY MIN(TransactionDate), SupplierId;

    -- Đặt hàng 3–5 ngày trước khi nhận, trong giờ hành chính
    UPDATE #PO SET
        OrderDate = DATEADD(MINUTE, (Tmp * 37) % 300, DATEADD(HOUR, 2, CAST(DATEADD(DAY, -(3 + SupplierId % 3), GroupDay) AS datetime))),
        CreatedBy = CASE WHEN Tmp % 4 = 0 THEN @ManagerName ELSE @WarehouseName END,
        UpdatedAt = RecvAt
    WHERE Kind = 'H';
    UPDATE #PO SET OrderDate = DATEADD(HOUR, -30, RecvAt) WHERE Kind = 'H' AND OrderDate >= RecvAt;
    UPDATE #PO SET ExpectedDate = DATEADD(DAY, 4, OrderDate) WHERE Kind = 'H';

    INSERT #POI (Tmp, ProductId, InvId, Quantity, Received, UnitCost)
    SELECT po.Tmp, r.ProductId, r.InvId, SUM(r.Quantity), SUM(r.Quantity), MAX(r.UnitCost)
    FROM #R r JOIN #PO po ON po.Kind = 'H' AND po.SupplierId = r.SupplierId AND po.GroupDay = r.RecvDay
    GROUP BY po.Tmp, r.ProductId, r.InvId;

    UPDATE po SET Notes = CASE WHEN n.Lines >= 3
                               THEN N'Đơn nhập định kỳ tháng ' + RIGHT('0' + CAST(MONTH(po.GroupDay) AS varchar(2)), 2) + N'/' + CAST(YEAR(po.GroupDay) AS varchar(4))
                               ELSE N'Nhập bổ sung do tồn kho thấp' END
    FROM #PO po JOIN (SELECT Tmp, Lines = COUNT(*) FROM #POI GROUP BY Tmp) n ON n.Tmp = po.Tmp;

    -- Hai phiếu cũ: nhà cung cấp giao thiếu, đóng phiếu
    ;WITH c AS (
        SELECT TOP 2 po.Tmp FROM #PO po
        WHERE po.Kind = 'H' AND po.RecvAt < DATEADD(DAY, -60, @Now)
          AND (SELECT COUNT(*) FROM #POI i WHERE i.Tmp = po.Tmp) >= 3
        ORDER BY CHECKSUM(po.Tmp * 7919))
    UPDATE po SET Status = N'Closed',
                  Notes = po.Notes + CHAR(10) + N'[Closed] Nhà cung cấp báo hết hàng một mã, đóng phiếu thiếu 2 máy.'
    FROM #PO po JOIN c ON c.Tmp = po.Tmp;
    ;WITH t AS (
        SELECT i.*, k = ROW_NUMBER() OVER (PARTITION BY i.Tmp ORDER BY i.Quantity DESC, i.ProductId)
        FROM #POI i JOIN #PO po ON po.Tmp = i.Tmp WHERE po.Status = N'Closed')
    UPDATE t SET Quantity = Quantity + 2 WHERE k = 1;

    -- 4b. Phiếu đã huỷ với nhà cung cấp ngừng hợp tác
    DECLARE @BN int = (SELECT SupplierId FROM @SupMap WHERE Code = 'BN');
    INSERT #PO (Kind, SupplierId, OrderDate, ExpectedDate, Status, Notes, CreatedBy, UpdatedAt)
    VALUES ('C', @BN, DATEADD(DAY, -158, @Now), DATEADD(DAY, -153, @Now), N'Cancelled',
            N'Đặt máy văn phòng giá rẻ cho mùa tựu trường' + CHAR(10)
            + N'[Cancelled] Nhà cung cấp tự ý tăng giá 8% và lùi ngày giao, chuyển sang đặt nơi khác.',
            @WarehouseName, DATEADD(DAY, -155, @Now));
    INSERT #POI (Tmp, ProductId, InvId, Quantity, Received, UnitCost)
    SELECT TOP 3 (SELECT MAX(Tmp) FROM #PO WHERE Kind = 'C'), ps.ProductId, ps.InvId, 10, 0, ROUND(ps.Price * 0.8, -3)
    FROM #PS ps JOIN dbo.Products p ON p.Id = ps.ProductId
    WHERE p.IsActive = 1 AND ps.Price BETWEEN 9000000 AND 16000000
    ORDER BY CHECKSUM(ps.ProductId * 31);

    -- 4c. Phiếu đang mở cho hàng dưới điểm đặt hàng lại
    SELECT ps.*, Sold30 = -ISNULL((SELECT SUM(h.Quantity) FROM dbo.InventoryHistories h
                                   WHERE h.InventoryId = ps.InvId AND h.ReferenceType = N'Order'
                                     AND h.TransactionDate >= DATEADD(DAY, -30, @Now)), 0)
    INTO #Low
    FROM #PS ps JOIN dbo.Products p ON p.Id = ps.ProductId
    JOIN dbo.Inventories inv ON inv.Id = ps.InvId
    WHERE p.IsActive = 1 AND inv.Status <> 5 AND ps.SupplierId <> @BN AND ps.CurrentStock <= ps.ReorderPoint;

    SELECT TOP 3 SupplierId, k = ROW_NUMBER() OVER (ORDER BY COUNT(*) DESC, SUM(Sold30) DESC, SupplierId)
    INTO #OpenSup FROM #Low GROUP BY SupplierId ORDER BY COUNT(*) DESC, SUM(Sold30) DESC, SupplierId;

    INSERT #PO (Kind, SupplierId, OrderDate, ExpectedDate, Status, Notes, CreatedBy, UpdatedAt)
    SELECT 'O', s.SupplierId,
           CASE s.k WHEN 1 THEN DATEADD(DAY, -8, @Now) WHEN 2 THEN DATEADD(DAY, -2, @Now) ELSE DATEADD(HOUR, -1, @Now) END,
           CASE s.k WHEN 1 THEN DATEADD(DAY, -2, @Now) WHEN 2 THEN DATEADD(DAY, 3, @Now) ELSE DATEADD(DAY, 7, @Now) END,
           CASE s.k WHEN 1 THEN N'Partial' ELSE N'Pending' END,
           CASE s.k WHEN 3 THEN N'Đặt gấp hàng bán chạy trước đợt khuyến mãi cuối tháng'
                    ELSE N'Đặt theo gợi ý nhập hàng (tồn dưới điểm đặt hàng lại)' END,
           CASE s.k WHEN 3 THEN @ManagerName ELSE @WarehouseName END,
           CASE s.k WHEN 1 THEN DATEADD(DAY, -5, @Now) END
    FROM #OpenSup s ORDER BY s.k;

    INSERT #POI (Tmp, ProductId, InvId, Quantity, Received, UnitCost, rn)
    SELECT po.Tmp, l.ProductId, l.InvId,
           Quantity = CASE WHEN CEILING((l.ReorderPoint * 2 - l.CurrentStock) / 5.0) * 5 < 5 THEN 5
                           ELSE CAST(CEILING((l.ReorderPoint * 2 - l.CurrentStock) / 5.0) * 5 AS int) END,
           0,
           CASE WHEN l.AverageCost > 0 THEN ROUND(l.AverageCost, -3) ELSE ROUND(l.Price * 0.82, -3) END,
           l.rn
    FROM #PO po
    JOIN (SELECT *, rn = ROW_NUMBER() OVER (PARTITION BY SupplierId ORDER BY Sold30 DESC, CurrentStock, ProductId) FROM #Low) l
      ON l.SupplierId = po.SupplierId AND l.rn <= 5
    WHERE po.Kind = 'O';

    -- Phiếu nhận một phần: dòng 1 nhận đủ, dòng 2 nhận một nửa
    UPDATE i SET Received = CASE i.rn WHEN 1 THEN i.Quantity WHEN 2 THEN i.Quantity / 2 ELSE 0 END
    FROM #POI i JOIN #PO po ON po.Tmp = i.Tmp WHERE po.Kind = 'O' AND po.Status = N'Partial';

    -- Số phiếu PN{yyMMdd}-{000} theo ngày đặt (giờ VN), liên tục từ 001 như API sinh
    ;WITH n AS (
        SELECT Tmp, PurchaseNumber,
               New = 'PN' + CONVERT(varchar(6), DATEADD(HOUR, 7, OrderDate), 12) + '-'
                     + RIGHT('00' + CAST(ROW_NUMBER() OVER (PARTITION BY CAST(DATEADD(HOUR, 7, OrderDate) AS date)
                                                            ORDER BY OrderDate, Tmp) AS varchar(3)), 3)
        FROM #PO)
    UPDATE n SET PurchaseNumber = New;

    INSERT dbo.SupplierOrders (PurchaseNumber, SupplierId, OrderDate, Status, TotalAmount, DeliveryDate, Notes, CreatedAt, UpdatedAt, CreatedBy)
    SELECT po.PurchaseNumber, po.SupplierId, po.OrderDate, po.Status,
           (SELECT SUM(i.Quantity * i.UnitCost) FROM #POI i WHERE i.Tmp = po.Tmp),
           po.ExpectedDate, po.Notes, po.OrderDate, po.UpdatedAt, po.CreatedBy
    FROM #PO po ORDER BY po.OrderDate, po.Tmp;

    UPDATE po SET PoId = so.Id FROM #PO po JOIN dbo.SupplierOrders so ON so.PurchaseNumber = po.PurchaseNumber;

    INSERT dbo.SupplierOrderItems (SupplierOrderId, ProductId, Quantity, UnitCost, TotalCost, ReceivedQuantity, Notes)
    SELECT po.PoId, i.ProductId, i.Quantity, i.UnitCost, i.Quantity * i.UnitCost, i.Received, NULL
    FROM #POI i JOIN #PO po ON po.Tmp = i.Tmp
    ORDER BY po.PoId, i.ProductId;

    -- Lịch sử kho của 18 trỏ về phiếu nhập (ghi chú giống API: "Nhận hàng PN...")
    UPDATE h SET ReferenceType = N'SupplierOrder', ReferenceId = po.PoId, TransactionDate = po.RecvAt,
                 UnitCost = r.UnitCost, Notes = N'Nhận hàng ' + po.PurchaseNumber, CreatedBy = @WarehouseName
    FROM dbo.InventoryHistories h
    JOIN #R r ON r.HistId = h.Id
    JOIN #PO po ON po.Kind = 'H' AND po.SupplierId = r.SupplierId AND po.GroupDay = r.RecvDay;

    -- Đợt nhận của phiếu đang mở: cộng tồn, giá vốn bình quân, giá nhập gần nhất
    DECLARE @RecvAt datetime = DATEADD(DAY, -5, @Now);
    SELECT i.InvId, i.ProductId, i.Received, i.UnitCost, po.PoId, po.PurchaseNumber
    INTO #Recv
    FROM #POI i JOIN #PO po ON po.Tmp = i.Tmp
    WHERE po.Kind = 'O' AND i.Received > 0;

    INSERT dbo.InventoryHistories (InventoryId, TransactionType, Quantity, UnitCost, TransactionDate, ReferenceId, ReferenceType, Notes, CreatedBy)
    SELECT InvId, N'Purchase', Received, UnitCost, @RecvAt, PoId, N'SupplierOrder',
           N'Nhận hàng ' + PurchaseNumber + N' — Đợt 1: nhà cung cấp giao trước 2 mã, phần còn lại hẹn tuần sau', @WarehouseName
    FROM #Recv;

    UPDATE inv SET
        AverageCost = CASE WHEN inv.CurrentStock <= 0 THEN r.UnitCost
                           ELSE ROUND((inv.CurrentStock * inv.AverageCost + r.Received * r.UnitCost) / (inv.CurrentStock + r.Received), 2) END,
        LastPurchasePrice = r.UnitCost,
        CurrentStock = inv.CurrentStock + r.Received,
        Status = CASE WHEN inv.Status = 5 THEN 5
                      WHEN inv.CurrentStock + r.Received <= 0 THEN 3
                      WHEN inv.CurrentStock + r.Received <= inv.MinimumStock THEN 2 ELSE 1 END,
        LastUpdated = CASE WHEN inv.LastUpdated > @RecvAt THEN inv.LastUpdated ELSE @RecvAt END
    FROM dbo.Inventories inv JOIN #Recv r ON r.InvId = inv.Id;

    UPDATE p SET InStock = inv.CurrentStock
    FROM dbo.Products p JOIN dbo.Inventories inv ON inv.ProductId = p.Id
    WHERE p.Id IN (SELECT ProductId FROM #Recv);

    -- Giá nhập gần nhất theo phiếu đã nhận
    UPDATE inv SET LastPurchasePrice = x.UnitCost
    FROM dbo.Inventories inv
    JOIN (SELECT i.InvId, i.UnitCost, k = ROW_NUMBER() OVER (PARTITION BY i.InvId ORDER BY po.RecvAt DESC)
          FROM #POI i JOIN #PO po ON po.Tmp = i.Tmp WHERE po.Kind = 'H') x ON x.InvId = inv.Id AND x.k = 1
    WHERE inv.Id NOT IN (SELECT InvId FROM #Recv);

    -- Nhật ký cho các phiếu gần đây
    INSERT dbo.AuditLogs (UserId, EntityName, EntityId, Action, OldValues, NewValues, CreatedAt)
    SELECT CASE WHEN po.CreatedBy = @ManagerName THEN @ManagerId ELSE @WarehouseId END,
           N'SupplierOrder', po.PurchaseNumber, N'CREATE', NULL,
           N'{"supplierId":' + CAST(po.SupplierId AS nvarchar(10)) + N',"lines":' + CAST((SELECT COUNT(*) FROM #POI i WHERE i.Tmp = po.Tmp) AS nvarchar(10))
           + N',"total":' + CAST(CAST((SELECT SUM(i.Quantity * i.UnitCost) FROM #POI i WHERE i.Tmp = po.Tmp) AS bigint) AS nvarchar(20)) + N'}',
           po.OrderDate
    FROM #PO po WHERE po.OrderDate >= DATEADD(DAY, -45, @Now)
    UNION ALL
    SELECT @WarehouseId, N'SupplierOrder', po.PurchaseNumber, N'RECEIVE', N'{"status":"Pending"}',
           N'{"status":"' + po.Status + N'"}', ISNULL(po.RecvAt, @RecvAt)
    FROM #PO po WHERE (po.Kind = 'H' AND po.RecvAt >= DATEADD(DAY, -45, @Now)) OR (po.Kind = 'O' AND po.Status = N'Partial')
    UNION ALL
    SELECT @WarehouseId, N'SupplierOrder', po.PurchaseNumber, N'CANCEL', N'{"status":"Pending"}',
           N'{"status":"Cancelled","reason":"Nhà cung cấp tự ý tăng giá 8% và lùi ngày giao"}', po.UpdatedAt
    FROM #PO po WHERE po.Kind = 'C';

    SELECT @Msg = N'20_seed: ' + CAST(COUNT(*) AS nvarchar(10)) + N' phiếu nhập ('
                  + CAST(SUM(CASE WHEN Kind = 'O' THEN 1 ELSE 0 END) AS nvarchar(10)) + N' đang mở).' FROM #PO;
    PRINT @Msg;
END;

/* ---------------------------------------------------------------------
   5. Kiểm kho
   --------------------------------------------------------------------- */
IF EXISTS (SELECT 1 FROM dbo.StocktakeSessions)
    PRINT N'20_seed: đã có phiếu kiểm kho, bỏ qua phần kiểm kho.';
ELSE
BEGIN
    DECLARE @St1 datetime = DATEADD(HOUR, 2, CAST(DATEADD(DAY, -24, @TodayVN) AS datetime));   -- 09:00 VN
    DECLARE @St2 datetime = DATEADD(HOUR, 7, CAST(DATEADD(DAY, -2, @TodayVN) AS datetime));    -- 14:00 VN
    DECLARE @St3 datetime = DATEADD(HOUR, -3, @Now);

    CREATE TABLE #S (k int PRIMARY KEY, Code varchar(30), Title nvarchar(200), Status varchar(20), Scope nvarchar(300), Notes nvarchar(1000),
                     ReviewNote nvarchar(1000), CreatedAt datetime, SubmittedAt datetime NULL, ReviewedAt datetime NULL, Id int NULL);
    INSERT #S VALUES
     (1, 'KK' + CONVERT(varchar(6), DATEADD(HOUR, 7, @St1), 12) + '-01', N'Kiểm kho định kỳ kệ A01 (laptop gaming)', 'Approved',
         N'Vị trí: Kho HN - A01', N'Kiểm định kỳ hằng tháng. Đếm cả máy trưng bày.',
         N'Đã đối chiếu camera và phiếu xuất, đồng ý cân bằng kho.', @St1, DATEADD(HOUR, 4, @St1), DATEADD(HOUR, 26, @St1), NULL),
     (2, 'KK' + CONVERT(varchar(6), DATEADD(HOUR, 7, @St2), 12) + '-01', N'Kiểm kho MacBook trước đợt khuyến mãi', 'Submitted',
         N'Thương hiệu: Apple', N'Chốt số tồn trước khi chạy khuyến mãi cuối tháng.',
         NULL, @St2, DATEADD(MINUTE, 210, @St2), NULL, NULL),
     (3, 'KK' + CONVERT(varchar(6), DATEADD(HOUR, 7, @St3), 12) + '-01', N'Kiểm kho kệ B01 (ultrabook)', 'Counting',
         N'Vị trí: Kho HN - B01', NULL, NULL, @St3, NULL, NULL, NULL);

    INSERT dbo.StocktakeSessions (Code, Title, Status, Scope, Notes, ReviewNote, CreatedByUserId, CreatedAt,
                                  SubmittedByUserId, SubmittedAt, ReviewedByUserId, ReviewedAt)
    SELECT Code, Title, Status, Scope, Notes, ReviewNote, @AuditorId, CreatedAt,
           CASE WHEN SubmittedAt IS NOT NULL THEN @AuditorId END, SubmittedAt,
           CASE WHEN ReviewedAt IS NOT NULL THEN @WarehouseId END, ReviewedAt
    FROM #S ORDER BY k;
    UPDATE s SET Id = x.Id FROM #S s JOIN dbo.StocktakeSessions x ON x.Code = s.Code;

    CREATE TABLE #SI (k int, InvId int, ProductId int, SystemQty int, Counted int NULL, Note nvarchar(500) NULL,
                      CountedAt datetime NULL, rn int, PRIMARY KEY (k, InvId));

    -- Số tồn hệ thống lúc tạo phiếu = tồn hiện tại − biến động sau thời điểm đó
    INSERT #SI (k, InvId, ProductId, SystemQty, rn)
    SELECT s.k, inv.Id, inv.ProductId,
           CASE WHEN inv.CurrentStock - ISNULL(h.After, 0) < 0 THEN 0 ELSE inv.CurrentStock - ISNULL(h.After, 0) END,
           ROW_NUMBER() OVER (PARTITION BY s.k ORDER BY inv.Location, inv.ProductId)
    FROM #S s
    JOIN dbo.Inventories inv ON inv.Status <> 5 AND (
            (s.k = 1 AND inv.Location LIKE N'Kho HN - A01%')
         OR (s.k = 2 AND inv.ProductId IN (SELECT p.Id FROM dbo.Products p JOIN dbo.Brands b ON b.Id = p.BrandId
                                           WHERE b.Slug = 'apple' AND p.IsActive = 1))
         OR (s.k = 3 AND inv.Location LIKE N'Kho HN - B01%'))
    JOIN dbo.Products p ON p.Id = inv.ProductId AND p.IsActive = 1
    OUTER APPLY (SELECT After = SUM(hh.Quantity) FROM dbo.InventoryHistories hh
                 WHERE hh.InventoryId = inv.Id AND hh.TransactionDate > s.CreatedAt) h;

    -- Một sản phẩm chỉ nằm trong một phiếu đang mở (như API)
    DELETE si FROM #SI si WHERE si.k = 3 AND EXISTS (SELECT 1 FROM #SI o WHERE o.k = 2 AND o.InvId = si.InvId);
    ;WITH r AS (SELECT rn, n = ROW_NUMBER() OVER (PARTITION BY k ORDER BY rn) FROM #SI) UPDATE r SET rn = n;

    -- Đã đếm: phiếu 1, 2 đủ; phiếu 3 khoảng một nửa
    UPDATE si SET Counted = si.SystemQty,
                  CountedAt = DATEADD(MINUTE, 20 + si.rn * 3, s.CreatedAt)
    FROM #SI si JOIN #S s ON s.k = si.k
    WHERE si.k IN (1, 2) OR si.rn <= (SELECT COUNT(*) FROM #SI x WHERE x.k = 3) / 2;

    -- Chênh lệch
    ;WITH d AS (
        SELECT si.*, j = ROW_NUMBER() OVER (PARTITION BY si.k ORDER BY CHECKSUM(si.InvId * 131 + si.k))
        FROM #SI si WHERE si.Counted IS NOT NULL AND si.SystemQty >= 2)
    UPDATE d SET
        Counted = Counted + CASE
            WHEN k = 1 AND j = 1 THEN -1 WHEN k = 1 AND j = 2 THEN -1 WHEN k = 1 AND j = 3 THEN 1 WHEN k = 1 AND j = 4 THEN -2
            WHEN k = 2 AND j = 1 THEN -1 WHEN k = 2 AND j = 2 THEN 1
            WHEN k = 3 AND j = 1 THEN -1 ELSE 0 END,
        Note = CASE
            WHEN k = 1 AND j = 1 THEN N'Thiếu 1 máy, nghi thất lạc khi chuyển kệ'
            WHEN k = 1 AND j = 2 THEN N'1 máy hộp móp nặng, tách sang khu hàng lỗi'
            WHEN k = 1 AND j = 3 THEN N'Dư 1 máy: đơn huỷ chưa nhập lại hệ thống'
            WHEN k = 1 AND j = 4 THEN N'Thiếu 2 máy, đã báo quản lý kiểm tra camera'
            WHEN k = 2 AND j = 1 THEN N'1 máy đang trưng bày ở showroom, chưa làm phiếu chuyển kho'
            WHEN k = 2 AND j = 2 THEN N'Dư 1 máy khách trả, chờ nhập lại'
            WHEN k = 3 AND j = 1 THEN N'Đếm thiếu 1, đang tìm ở khu trưng bày'
            ELSE Note END
    WHERE (k = 1 AND j <= 4) OR (k = 2 AND j <= 2) OR (k = 3 AND j = 1);

    INSERT dbo.StocktakeItems (SessionId, InventoryId, ProductId, SystemQuantity, CountedQuantity, AdjustedQuantity, Note, CountedByUserId, CountedAt)
    SELECT s.Id, si.InvId, si.ProductId, si.SystemQty, si.Counted, NULL, si.Note,
           CASE WHEN si.Counted IS NOT NULL THEN @AuditorId END, si.CountedAt
    FROM #SI si JOIN #S s ON s.k = si.k
    ORDER BY s.k, si.rn;

    -- Phiếu 1 đã duyệt: áp chênh lệch lên tồn hiện tại (không âm), ghi lịch sử như API
    DECLARE @S1 int = (SELECT Id FROM #S WHERE k = 1);
    DECLARE @S1Code varchar(30) = (SELECT Code FROM #S WHERE k = 1);
    DECLARE @S1Reviewed datetime = (SELECT ReviewedAt FROM #S WHERE k = 1);

    UPDATE it SET AdjustedQuantity = CASE WHEN inv.CurrentStock + (it.CountedQuantity - it.SystemQuantity) < 0
                                          THEN -inv.CurrentStock ELSE it.CountedQuantity - it.SystemQuantity END
    FROM dbo.StocktakeItems it JOIN dbo.Inventories inv ON inv.Id = it.InventoryId
    WHERE it.SessionId = @S1;

    INSERT dbo.InventoryHistories (InventoryId, TransactionType, Quantity, UnitCost, TransactionDate, ReferenceId, ReferenceType, Notes, CreatedBy)
    SELECT it.InventoryId, N'Adjustment', it.AdjustedQuantity, inv.AverageCost, @S1Reviewed, @S1, N'Stocktake',
           N'Kiểm kho ' + @S1Code + N': hệ thống ' + CAST(it.SystemQuantity AS nvarchar(10)) + N', đếm được '
           + CAST(it.CountedQuantity AS nvarchar(10)) + ISNULL(N' — ' + it.Note, N''), @WarehouseName
    FROM dbo.StocktakeItems it JOIN dbo.Inventories inv ON inv.Id = it.InventoryId
    WHERE it.SessionId = @S1 AND it.AdjustedQuantity <> 0;

    UPDATE inv SET CurrentStock = inv.CurrentStock + it.AdjustedQuantity,
                   Status = CASE WHEN inv.CurrentStock + it.AdjustedQuantity <= 0 THEN 3
                                 WHEN inv.CurrentStock + it.AdjustedQuantity <= inv.MinimumStock THEN 2 ELSE 1 END,
                   LastUpdated = CASE WHEN inv.LastUpdated > @S1Reviewed THEN inv.LastUpdated ELSE @S1Reviewed END
    FROM dbo.Inventories inv JOIN dbo.StocktakeItems it ON it.InventoryId = inv.Id
    WHERE it.SessionId = @S1 AND it.AdjustedQuantity <> 0;

    UPDATE p SET InStock = inv.CurrentStock
    FROM dbo.Products p JOIN dbo.Inventories inv ON inv.ProductId = p.Id
    JOIN dbo.StocktakeItems it ON it.InventoryId = inv.Id
    WHERE it.SessionId = @S1 AND it.AdjustedQuantity <> 0;

    INSERT dbo.AuditLogs (UserId, EntityName, EntityId, Action, NewValues, CreatedAt)
    SELECT @AuditorId, N'Stocktake', s.Code, N'CREATE',
           N'{"code":"' + s.Code + N'","title":"' + s.Title + N'","items":' + CAST((SELECT COUNT(*) FROM #SI si WHERE si.k = s.k) AS nvarchar(10)) + N'}',
           s.CreatedAt
    FROM #S s
    UNION ALL
    SELECT @AuditorId, N'Stocktake', s.Code, N'SUBMIT',
           N'{"discrepancies":' + CAST((SELECT COUNT(*) FROM #SI si WHERE si.k = s.k AND si.Counted <> si.SystemQty) AS nvarchar(10)) + N'}',
           s.SubmittedAt
    FROM #S s WHERE s.SubmittedAt IS NOT NULL
    UNION ALL
    SELECT @WarehouseId, N'Stocktake', s.Code, N'APPROVE',
           N'{"adjustedLines":' + CAST((SELECT COUNT(*) FROM dbo.StocktakeItems it WHERE it.SessionId = s.Id AND it.AdjustedQuantity <> 0) AS nvarchar(10))
           + N',"units":' + CAST((SELECT ISNULL(SUM(it.AdjustedQuantity), 0) FROM dbo.StocktakeItems it WHERE it.SessionId = s.Id) AS nvarchar(10)) + N'}',
           s.ReviewedAt
    FROM #S s WHERE s.ReviewedAt IS NOT NULL;

    SELECT @Msg = N'20_seed: 3 phiếu kiểm kho, ' + CAST(COUNT(*) AS nvarchar(10)) + N' dòng.' FROM #SI;
    PRINT @Msg;
END;

/* ---------------------------------------------------------------------
   6. Blog giới thiệu web
   --------------------------------------------------------------------- */
DECLARE @Img nvarchar(100) = N'https://images.unsplash.com/photo-';
DECLARE @ImgQ nvarchar(100) = N'?w=1200&h=630&fit=crop&q=80&fm=jpg';

DECLARE @Posts TABLE (k int, Slug varchar(220), Title nvarchar(200), Category nvarchar(50), Excerpt nvarchar(500), Cover nvarchar(500),
                      IsFeatured bit, Status nvarchar(20), DaysAgo int NULL, Views int, Author int, Content nvarchar(max));

INSERT @Posts VALUES
(1, 'chao-mung-den-voi-e-laptopshop', N'Chào mừng bạn đến với E-LaptopShop', N'Giới thiệu',
 N'E-LaptopShop là cửa hàng laptop chính hãng với hơn 1.300 mẫu máy, bảo hành 24 tháng, giao hàng toàn quốc và đội ngũ tư vấn sẵn sàng giúp bạn chọn đúng chiếc máy cho công việc, học tập hay giải trí.',
 @Img + N'1498050108023-c5249f4df085' + @ImgQ, 1, N'PUBLISHED', 150, 4820, @AdminId,
 N'<p>Xin chào! <strong>E-LaptopShop</strong> ra đời với một mục tiêu đơn giản: giúp mỗi người chọn được chiếc laptop <em>vừa đủ</em> cho nhu cầu của mình, không thừa cấu hình, không thiếu hiệu năng.</p>
<h2>Bạn tìm thấy gì ở E-LaptopShop?</h2>
<ul>
<li><strong>Hơn 1.300 mẫu laptop</strong> từ Apple, Dell, HP, Lenovo, Asus, Acer, MSI và nhiều hãng khác, chia theo nhu cầu: ultrabook mỏng nhẹ, laptop văn phòng, gaming, đồ hoạ, máy trạm.</li>
<li><strong>Thông số rõ ràng</strong>: CPU, RAM, ổ cứng, màn hình, trọng lượng… được trình bày theo cùng một cách để bạn dễ so sánh.</li>
<li><strong>Giá minh bạch</strong>: giá niêm yết, giá khuyến mãi và quà tặng kèm hiển thị ngay trên trang sản phẩm.</li>
</ul>
<h2>Mua sắm yên tâm</h2>
<ul>
<li><strong>Bảo hành 24 tháng</strong> cho mọi máy, phiếu bảo hành điện tử được tạo tự động khi đơn giao thành công.</li>
<li><strong>Giao hàng toàn quốc</strong>: phí tiêu chuẩn 30.000đ, <strong>miễn phí cho đơn từ 10 triệu</strong>; giao nhanh 50.000đ; hoặc nhận máy miễn phí tại showroom.</li>
<li><strong>Thanh toán linh hoạt</strong>: khi nhận hàng (COD), chuyển khoản hoặc bằng <a href="/wallet">Ví E-Laptop</a>.</li>
<li><strong>Đổi trả và bảo hành trực tuyến</strong>: gửi yêu cầu ngay trong trang <a href="/orders">Đơn hàng của tôi</a>, theo dõi trạng thái xử lý từng bước.</li>
</ul>
<blockquote>Mỗi đơn hàng giao thành công đều được tích điểm thành viên. Lên hạng Bạc, Vàng, Bạch Kim để được giảm giá trực tiếp cho những lần mua sau.</blockquote>
<h2>Bắt đầu từ đâu?</h2>
<p>Nếu bạn chưa biết chọn máy nào, hãy đọc các bài <a href="/blog?category=T%C6%B0%20v%E1%BA%A5n%20ch%E1%BB%8Dn%20m%C3%A1y">Tư vấn chọn máy</a> trên blog, hoặc vào trang <a href="/products">Sản phẩm</a> và lọc theo ngân sách, hãng, nhu cầu. Cần người tư vấn trực tiếp? Ghé <a href="/contact">showroom</a> của chúng tôi để trải nghiệm máy thật.</p>
<p>Cảm ơn bạn đã ghé thăm. Chúc bạn tìm được chiếc laptop ưng ý!</p>'),

(2, 'chinh-sach-bao-hanh-24-thang', N'Chính sách bảo hành 24 tháng: những điều bạn cần biết', N'Hướng dẫn',
 N'Mọi laptop mua tại E-LaptopShop đều được bảo hành 24 tháng. Bài viết giải thích phiếu bảo hành điện tử, cách tra cứu và các bước gửi yêu cầu bảo hành hoặc đổi trả.',
 @Img + N'1525547719571-a2d4ac8945e2' + @ImgQ, 0, N'PUBLISHED', 120, 2315, @ContentId,
 N'<p>Bảo hành là phần quan trọng không kém giá bán. Tại E-LaptopShop, <strong>mọi laptop đều được bảo hành 24 tháng</strong> kể từ ngày mua.</p>
<h2>Phiếu bảo hành điện tử</h2>
<p>Khi đơn hàng chuyển sang trạng thái <strong>Đã giao</strong>, hệ thống tự tạo phiếu bảo hành cho từng sản phẩm trong đơn. Mỗi phiếu có mã riêng dạng <code>WR-2026-xxxxxx</code>, ghi rõ ngày bắt đầu và ngày hết hạn. Bạn không cần giữ giấy tờ, chỉ cần đăng nhập tài khoản.</p>
<h2>Tra cứu bảo hành</h2>
<ol>
<li>Đăng nhập và vào <a href="/orders">Đơn hàng của tôi</a>.</li>
<li>Mở đơn hàng đã giao để xem phiếu bảo hành của từng máy.</li>
<li>Hoặc tra cứu nhanh bằng mã phiếu tại trang <a href="/warranty">Bảo hành</a>.</li>
</ol>
<h2>Gửi yêu cầu bảo hành, đổi trả</h2>
<p>Trong chi tiết đơn hàng, chọn <strong>Yêu cầu đổi trả</strong>, mô tả tình trạng máy và đính kèm hình ảnh nếu có. Bộ phận chăm sóc khách hàng sẽ phản hồi và cập nhật trạng thái để bạn theo dõi trực tuyến.</p>
<blockquote>Mẹo: chụp lại tình trạng máy ngay khi nhận hàng và giữ nguyên hộp trong vài tuần đầu. Việc đổi trả sẽ nhanh hơn rất nhiều.</blockquote>
<h2>Những trường hợp không được bảo hành</h2>
<ul>
<li>Máy rơi vỡ, vào nước hoặc có dấu hiệu tác động vật lý.</li>
<li>Tem bảo hành bị rách, máy đã được sửa chữa ở nơi khác.</li>
<li>Lỗi phần mềm do cài đặt của người dùng (vẫn được hỗ trợ cài đặt lại có tính phí).</li>
</ul>
<p>Có thắc mắc về trường hợp cụ thể? Liên hệ chúng tôi qua trang <a href="/contact">Liên hệ</a>.</p>'),

(3, 'chon-laptop-cho-sinh-vien-2026', N'Chọn laptop cho sinh viên 2026: 5 tiêu chí quan trọng', N'Tư vấn chọn máy',
 N'Ngân sách có hạn nhưng cần dùng bền 4 năm đại học? 5 tiêu chí dưới đây giúp sinh viên chọn laptop đủ mạnh, đủ nhẹ và không lãng phí tiền.',
 @Img + N'1496181133206-80ce9b88a853' + @ImgQ, 1, N'PUBLISHED', 90, 6930, @ContentId,
 N'<p>Mùa tựu trường nào cũng vậy, câu hỏi chúng tôi nhận nhiều nhất là: <em>"Sinh viên nên mua laptop nào?"</em>. Câu trả lời phụ thuộc vào ngành học, nhưng có 5 tiêu chí áp dụng cho hầu hết mọi người.</p>
<h2>1. Đặt ngân sách trước, rồi mới chọn hãng</h2>
<ul>
<li><strong>Dưới 15 triệu</strong>: đủ cho học online, soạn thảo, lướt web. Ưu tiên máy có SSD và RAM 8 GB trở lên.</li>
<li><strong>15–25 triệu</strong>: lựa chọn cân bằng nhất, chạy tốt các phần mềm chuyên ngành phổ biến.</li>
<li><strong>Trên 25 triệu</strong>: dành cho ngành thiết kế, kiến trúc, kỹ thuật cần GPU rời hoặc màn hình chuẩn màu.</li>
</ul>
<h2>2. RAM 16 GB là mức an toàn</h2>
<p>Trình duyệt nhiều tab, Zoom, Office và một IDE lập trình cùng lúc có thể dùng hết 8 GB. Nếu máy hàn RAM, hãy chọn sẵn bản 16 GB.</p>
<h2>3. SSD tối thiểu 512 GB</h2>
<p>Tài liệu, phần mềm và ảnh chụp sau 4 năm chiếm nhiều chỗ hơn bạn nghĩ. SSD cũng giúp máy khởi động và mở ứng dụng nhanh hơn hẳn ổ HDD.</p>
<h2>4. Trọng lượng và pin</h2>
<p>Bạn sẽ mang máy lên giảng đường mỗi ngày. Máy dưới <strong>1,5 kg</strong> và pin thực tế 7–8 tiếng sẽ đỡ mệt hơn rất nhiều. Đừng quên tính cả cục sạc.</p>
<h2>5. Màn hình dịu mắt</h2>
<p>Màn hình IPS hoặc OLED, độ phân giải Full HD trở lên, độ sáng khoảng 300 nit để học lâu không mỏi mắt.</p>
<blockquote>Gợi ý: vào trang <a href="/products">Sản phẩm</a>, lọc danh mục <strong>Ultrabook</strong> hoặc <strong>Notebook</strong> và đặt khoảng giá phù hợp để có danh sách ngắn trong vài giây.</blockquote>
<p>Còn phân vân? Ghé <a href="/contact">showroom</a> mang theo danh sách phần mềm bạn hay dùng, nhân viên sẽ giúp bạn chọn cấu hình vừa đủ.</p>'),

(4, 'laptop-gaming-hay-laptop-do-hoa', N'Laptop gaming hay laptop đồ hoạ: khác nhau ở đâu?', N'Tư vấn chọn máy',
 N'Cùng có GPU mạnh nhưng laptop gaming và laptop đồ hoạ được tối ưu cho hai mục đích khác nhau. So sánh màn hình, tản nhiệt, trọng lượng để chọn đúng máy.',
 N'https://images.pexels.com/photos/19012051/pexels-photo-19012051.jpeg?auto=compress&cs=tinysrgb&w=1200&h=630&fit=crop', 1, N'PUBLISHED', 60, 3874, @ContentId,
 N'<p>Nhiều bạn làm thiết kế mua laptop gaming vì "card mạnh", rồi thất vọng vì màu hiển thị sai lệch. Ngược lại, game thủ mua máy đồ hoạ lại thấy khung hình không mượt. Hãy xem hai dòng máy khác nhau ở đâu.</p>
<h2>Màn hình: tần số quét hay độ chuẩn màu</h2>
<ul>
<li><strong>Gaming</strong>: ưu tiên tần số quét 144–240 Hz, thời gian phản hồi thấp để chuyển động mượt.</li>
<li><strong>Đồ hoạ</strong>: ưu tiên độ phủ màu sRGB/DCI-P3 cao, độ phân giải 2K–4K, đã được cân chỉnh màu từ nhà máy.</li>
</ul>
<h2>GPU và CPU</h2>
<p>Game phụ thuộc nhiều vào GPU. Dựng video, render 3D và xử lý ảnh RAW cần cả CPU nhiều nhân lẫn VRAM lớn. Với đồ hoạ chuyên nghiệp, hãy xem thêm dòng <strong>Workstation</strong>.</p>
<h2>Tản nhiệt, độ ồn và trọng lượng</h2>
<p>Laptop gaming thường dày, nặng 2–2,8 kg, quạt lớn để giữ hiệu năng cao lâu dài. Máy đồ hoạ hướng tới thiết kế gọn, êm hơn để mang đi gặp khách hàng.</p>
<h2>Vậy chọn thế nào?</h2>
<ol>
<li>Chủ yếu chơi game: chọn <strong>Gaming</strong>, màn 144 Hz trở lên.</li>
<li>Chủ yếu thiết kế, dựng phim: chọn máy có màn chuẩn màu, RAM 32 GB, hoặc <strong>Workstation</strong>.</li>
<li>Làm cả hai: chọn máy gaming có màn hình độ phủ màu cao (100% sRGB trở lên).</li>
</ol>
<p>Xem ngay các mẫu trong mục <a href="/products">Sản phẩm</a>, lọc theo danh mục Gaming hoặc Workstation.</p>'),

(5, 'vi-e-laptop-va-hang-thanh-vien', N'Ví E-Laptop và hạng thành viên: tích điểm, nhận ưu đãi', N'Khuyến mãi',
 N'Thanh toán nhanh bằng Ví E-Laptop, tích điểm cho mỗi đơn giao thành công và lên hạng Bạc, Vàng, Bạch Kim để được giảm giá trực tiếp đến 8%.',
 @Img + N'1541807084-5c52b6b3adef' + @ImgQ, 0, N'PUBLISHED', 30, 1932, @ContentId,
 N'<p>Khách hàng thân thiết của E-LaptopShop được hưởng ưu đãi tự động, không cần nhớ mã giảm giá.</p>
<h2>Ví E-Laptop</h2>
<ul>
<li><strong>Nạp tiền</strong> bằng mã nạp ví do cửa hàng phát hành, số dư cập nhật ngay.</li>
<li><strong>Thanh toán một chạm</strong> khi đặt hàng, không cần chuyển khoản.</li>
<li><strong>Hoàn tiền về ví</strong> ngay khi đơn thanh toán bằng ví bị huỷ hoặc được chấp nhận hoàn trả.</li>
</ul>
<p>Xem số dư và lịch sử giao dịch tại trang <a href="/wallet">Ví của tôi</a>.</p>
<h2>Tích điểm</h2>
<p>Mỗi <strong>1.000đ</strong> trong đơn hàng giao thành công được quy đổi thành <strong>1 điểm</strong>, nhân với hệ số của hạng thành viên hiện tại.</p>
<h2>Hạng thành viên</h2>
<table>
<thead><tr><th>Hạng</th><th>Tổng chi tiêu</th><th>Giảm giá mỗi đơn</th><th>Hệ số điểm</th></tr></thead>
<tbody>
<tr><td>Đồng</td><td>Từ 0đ</td><td>0%</td><td>x1,0</td></tr>
<tr><td>Bạc</td><td>Từ 5 triệu</td><td>2%</td><td>x1,2</td></tr>
<tr><td>Vàng</td><td>Từ 30 triệu</td><td>5%</td><td>x1,5</td></tr>
<tr><td>Bạch Kim</td><td>Từ 100 triệu</td><td>8%</td><td>x2,0</td></tr>
</tbody>
</table>
<p>Hạng được nâng tự động theo tổng chi tiêu. Mức giảm giá áp dụng thẳng vào tổng đơn ở bước thanh toán.</p>
<blockquote>Ví dụ: khách hạng Vàng mua máy 25 triệu được giảm 5% (1.250.000đ) và nhận khoảng 1,5 lần số điểm so với hạng Đồng.</blockquote>'),

(6, 'trai-nghiem-tai-showroom-e-laptopshop', N'Ghé showroom E-LaptopShop: trải nghiệm trước khi mua', N'Giới thiệu',
 N'Cầm thử máy, gõ thử bàn phím, so sánh màn hình tận mắt rồi mới quyết định. Showroom E-LaptopShop mở cửa 8:00–22:00 mỗi ngày và nhận đơn đặt online.',
 @Img + N'1517336714731-489689fd1ca8' + @ImgQ, 0, N'PUBLISHED', 10, 845, @ContentId,
 N'<p>Mua laptop online tiện, nhưng có những thứ phải cầm tận tay mới biết: độ nảy bàn phím, trọng lượng thực, độ sáng màn hình ngoài trời. Đó là lý do showroom E-LaptopShop luôn có máy trưng bày để bạn trải nghiệm.</p>
<h2>Tại showroom bạn có thể</h2>
<ul>
<li>Dùng thử các mẫu đang bán chạy, so sánh nhiều máy đặt cạnh nhau.</li>
<li>Được tư vấn cấu hình theo phần mềm bạn sử dụng.</li>
<li>Cài đặt phần mềm cơ bản, chuyển dữ liệu từ máy cũ.</li>
<li>Nhận máy đã đặt online, <strong>miễn phí giao hàng</strong> khi chọn hình thức nhận tại cửa hàng.</li>
</ul>
<h2>Giờ mở cửa</h2>
<p>Thứ 2 – Chủ nhật: <strong>8:00 – 22:00</strong>, kể cả ngày lễ.</p>
<h2>Đặt online, nhận tại cửa hàng</h2>
<ol>
<li>Chọn sản phẩm và thêm vào giỏ hàng.</li>
<li>Ở bước giao hàng, chọn <strong>Nhận tại cửa hàng</strong>.</li>
<li>Khi đơn sẵn sàng, bạn nhận thông báo và đến lấy máy, kiểm tra trước khi thanh toán.</li>
</ol>
<p>Địa chỉ và bản đồ chỉ đường từng showroom có tại trang <a href="/contact">Liên hệ</a>. Hẹn gặp bạn!</p>'),

(7, 'meo-keo-dai-tuoi-tho-pin-laptop', N'7 mẹo kéo dài tuổi thọ pin laptop', N'Hướng dẫn',
 N'Pin là linh kiện hao mòn nhanh nhất của laptop. 7 thói quen đơn giản giúp pin bền hơn và giữ thời lượng sử dụng sau nhiều năm.',
 @Img + N'1484788984921-03950022c9ef' + @ImgQ, 0, N'PENDING', NULL, 0, @ContentId,
 N'<p>Pin lithium-ion sẽ chai dần theo thời gian, nhưng thói quen sử dụng quyết định nó chai nhanh hay chậm.</p>
<ol>
<li><strong>Giữ pin trong khoảng 20–80%</strong> khi có thể. Nhiều hãng có chế độ giới hạn sạc 80%, hãy bật lên nếu bạn thường cắm sạc cả ngày.</li>
<li><strong>Tránh nhiệt độ cao</strong>: không đặt máy trên chăn, gối; vệ sinh khe tản nhiệt định kỳ.</li>
<li><strong>Dùng sạc chính hãng</strong> hoặc sạc đạt chuẩn công suất phù hợp.</li>
<li><strong>Giảm độ sáng màn hình</strong> và tắt đèn nền bàn phím khi không cần.</li>
<li><strong>Bật chế độ tiết kiệm pin</strong> khi đi học, đi làm cả ngày.</li>
<li><strong>Cập nhật BIOS và driver</strong>: các bản cập nhật thường cải thiện quản lý năng lượng.</li>
<li><strong>Cất giữ ở mức 50%</strong> nếu không dùng máy trong thời gian dài.</li>
</ol>
<p>Pin giảm dưới 70% dung lượng thiết kế trong thời gian bảo hành? Gửi yêu cầu kiểm tra trong trang <a href="/orders">Đơn hàng của tôi</a>.</p>'),

(8, 'laptop-mong-nhe-dang-mua-dau-nam', N'Top laptop mỏng nhẹ đáng mua đầu năm', N'Tư vấn chọn máy',
 N'Bản nháp: danh sách ultrabook dưới 1,3 kg, pin trên 10 tiếng, chia theo ngân sách.',
 NULL, 0, N'DRAFT', NULL, 0, @ContentId,
 N'<p>Bản nháp. Cần bổ sung: 3 mẫu dưới 20 triệu, 3 mẫu 20–35 triệu, 2 mẫu cao cấp. Mỗi mẫu có ảnh, cân nặng, thời lượng pin đo thực tế và link sản phẩm.</p>
<h2>Dưới 20 triệu</h2>
<p>(đang cập nhật)</p>');

DECLARE @NewPostIds TABLE (Id int);
INSERT dbo.Posts (AuthorUserId, Title, Slug, Excerpt, Content, CoverImageUrl, Category, IsFeatured, Status, PublishedAt, ViewCount, CreatedAt, UpdatedAt)
OUTPUT inserted.Id INTO @NewPostIds
SELECT p.Author, p.Title, p.Slug, p.Excerpt, p.Content, p.Cover, p.Category, p.IsFeatured, p.Status,
       CASE WHEN p.DaysAgo IS NOT NULL THEN DATEADD(HOUR, 2, CAST(DATEADD(DAY, -p.DaysAgo, @TodayVN) AS datetime)) END,
       p.Views,
       CASE WHEN p.DaysAgo IS NOT NULL THEN DATEADD(DAY, -2, DATEADD(HOUR, 2, CAST(DATEADD(DAY, -p.DaysAgo, @TodayVN) AS datetime)))
            WHEN p.Status = N'PENDING' THEN DATEADD(DAY, -3, @Now) ELSE DATEADD(HOUR, -20, @Now) END,
       CASE WHEN p.DaysAgo IS NOT NULL THEN DATEADD(HOUR, 2, CAST(DATEADD(DAY, -p.DaysAgo, @TodayVN) AS datetime))
            WHEN p.Status = N'PENDING' THEN DATEADD(DAY, -1, @Now) ELSE DATEADD(HOUR, -2, @Now) END
FROM @Posts p
WHERE NOT EXISTS (SELECT 1 FROM dbo.Posts x WHERE x.Slug = p.Slug)
ORDER BY p.k;

INSERT dbo.AuditLogs (UserId, EntityName, EntityId, Action, NewValues, CreatedAt)
SELECT ISNULL(x.AuthorUserId, @AdminId), N'Post', CAST(x.Id AS nvarchar(50)), N'CREATE',
       N'{"title":"' + x.Title + N'","slug":"' + x.Slug + N'"}', x.CreatedAt
FROM dbo.Posts x JOIN @NewPostIds n ON n.Id = x.Id
UNION ALL
SELECT @ManagerId, N'Post', CAST(x.Id AS nvarchar(50)), N'PUBLISH', N'{"status":"PUBLISHED"}', x.PublishedAt
FROM dbo.Posts x JOIN @NewPostIds n ON n.Id = x.Id
WHERE x.Status = N'PUBLISHED' AND x.AuthorUserId = @ContentId;

COMMIT TRANSACTION;

/* ---------------------------------------------------------------------
   Tóm tắt
   --------------------------------------------------------------------- */
SELECT Staff = (SELECT COUNT(*) FROM dbo.Users WHERE Email IN (N'it@elaptopshop.com', N'kiemkho@elaptopshop.com', N'noidung@elaptopshop.com')),
       Suppliers = (SELECT COUNT(*) FROM dbo.Suppliers),
       PurchaseOrders = (SELECT COUNT(*) FROM dbo.SupplierOrders),
       OpenPOs = (SELECT COUNT(*) FROM dbo.SupplierOrders WHERE Status IN (N'Pending', N'Partial')),
       Stocktakes = (SELECT COUNT(*) FROM dbo.StocktakeSessions),
       Posts = (SELECT COUNT(*) FROM dbo.Posts),
       AuditLogs = (SELECT COUNT(*) FROM dbo.AuditLogs);
SELECT Status, Orders = COUNT(*), Total = FORMAT(SUM(TotalAmount), 'N0', 'vi-VN')
FROM dbo.SupplierOrders GROUP BY Status ORDER BY COUNT(*) DESC;
