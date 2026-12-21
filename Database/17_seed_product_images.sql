/* =============================================================
   E-LaptopShop — Seed ảnh sản phẩm (ProductImages + SysFile)

   Ảnh lấy từ Unsplash và Pexels, link thẳng tới CDN của họ
   (Unsplash License / Pexels License: dùng miễn phí, kể cả thương mại,
   không bắt buộc ghi nguồn). Ảnh minh hoạ theo nhóm, KHÔNG phải ảnh
   đúng model. Muốn ảnh thật cho sản phẩm nổi bật: upload qua trang admin.

   Mỗi sản phẩm CHƯA có ảnh nhận 3 ảnh:
     DisplayOrder 0 = ảnh chính (IsMain = 1)
     DisplayOrder 1 = ảnh toàn máy khác cùng nhóm
     DisplayOrder 2 = ảnh cận cảnh (bàn phím, chi tiết)
   Nhóm ảnh chọn theo hãng / danh mục (xem CASE bên dưới).

   Mỗi ảnh có 1 bản ghi SysFile riêng (StorageType = 'external')
   vì giỏ hàng / đơn hàng đọc ảnh qua SysFile.FileUrl.

   Idempotent: sản phẩm đã có ảnh thì bỏ qua. Chạy lại an toàn.
   Chạy bằng sqlcmd với -f 65001 (tên danh mục tiếng Việt).
   ============================================================= */

SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID('tempdb..#Pool') IS NOT NULL DROP TABLE #Pool;
IF OBJECT_ID('tempdb..#Plan') IS NOT NULL DROP TABLE #Plan;

-- Src: U = Unsplash (photo-<id>), P = Pexels (<số id>)
-- Kind: M = ảnh toàn máy (dùng làm ảnh chính), X = ảnh cận cảnh / phụ
CREATE TABLE #Pool (
    PoolKey varchar(20) NOT NULL,
    Kind    char(1)     NOT NULL,
    Seq     int         NOT NULL,
    Src     char(1)     NOT NULL,
    ImgId   varchar(40) NOT NULL,
    Url     AS CAST(CASE Src
                 WHEN 'U' THEN 'https://images.unsplash.com/photo-' + ImgId + '?w=800&h=600&fit=crop&q=80&fm=jpg'
                 ELSE 'https://images.pexels.com/photos/' + ImgId + '/pexels-photo-' + ImgId + '.jpeg?auto=compress&cs=tinysrgb&w=800&h=600&fit=crop'
               END AS nvarchar(255)),
    PRIMARY KEY (PoolKey, Kind, Seq)
);

INSERT INTO #Pool (PoolKey, Kind, Seq, Src, ImgId) VALUES
-- APPLE: MacBook
('APPLE','M',1,'U','1496181133206-80ce9b88a853'),
('APPLE','M',2,'U','1611186871348-b1ce696e52c9'),
('APPLE','M',3,'U','1541807084-5c52b6b3adef'),
('APPLE','M',4,'U','1484788984921-03950022c9ef'),
('APPLE','M',5,'U','1629131726692-1accd0c53ce0'),
('APPLE','M',6,'U','1602080858428-57174f9431cf'),
('APPLE','M',7,'U','1606248897732-2c5ffe759c04'),
('APPLE','M',8,'U','1504707748692-419802cf939d'),
('APPLE','M',9,'U','1580522154071-c6ca47a859ad'),
('APPLE','M',10,'U','1517694712202-14dd9538aa97'),
('APPLE','X',1,'U','1517336714731-489689fd1ca8'),
('APPLE','X',2,'U','1525547719571-a2d4ac8945e2'),
('APPLE','X',3,'U','1603302576837-37561b2e2302'),
('APPLE','X',4,'U','1515343480029-43cdfe6b6aae'),
('APPLE','X',5,'U','1542393545-10f5cde2c810'),
('APPLE','X',6,'U','1498050108023-c5249f4df085'),

-- GAMING: laptop gaming, đèn RGB
('GAMING','M',1,'U','1640955014216-75201056c829'),
('GAMING','M',2,'P','19012051'),
('GAMING','M',3,'P','19012034'),
('GAMING','M',4,'P','16230157'),
('GAMING','M',5,'P','5948342'),
('GAMING','X',1,'P','29878038'),
('GAMING','X',2,'P','30459254'),
('GAMING','X',3,'P','32285847'),
('GAMING','X',4,'P','15766283'),
('GAMING','X',5,'P','1122528'),

-- GAMING_LENOVO: có ảnh Legion
('GAMING_LENOVO','M',1,'P','17784701'),
('GAMING_LENOVO','M',2,'U','1640955014216-75201056c829'),
('GAMING_LENOVO','M',3,'P','19012051'),
('GAMING_LENOVO','M',4,'P','16230157'),
('GAMING_LENOVO','X',1,'P','29878038'),
('GAMING_LENOVO','X',2,'P','30459254'),
('GAMING_LENOVO','X',3,'P','32285847'),
('GAMING_LENOVO','X',4,'P','15766283'),

-- GAMING_ACER: có ảnh Predator
('GAMING_ACER','M',1,'P','19012034'),
('GAMING_ACER','M',2,'P','19012051'),
('GAMING_ACER','M',3,'U','1640955014216-75201056c829'),
('GAMING_ACER','M',4,'P','5948342'),
('GAMING_ACER','X',1,'P','19012037'),
('GAMING_ACER','X',2,'P','29878038'),
('GAMING_ACER','X',3,'P','30459254'),
('GAMING_ACER','X',4,'P','32285847'),

-- CONV: 2-in-1, Surface
('CONV','M',1,'U','1587614382346-4ec70e388b28'),
('CONV','M',2,'U','1593642532842-98d0fd5ebc1a'),
('CONV','M',3,'U','1593642634367-d91a135587b5'),
('CONV','M',4,'U','1612831455359-970e23a1e4e9'),
('CONV','X',1,'P','3730210'),
('CONV','X',2,'P','20123611'),
('CONV','X',3,'P','4065712'),

-- WORK: workstation, đồ hoạ
('WORK','M',1,'U','1544099858-75feeb57f01b'),
('WORK','M',2,'U','1593642634443-44adaa06623a'),
('WORK','M',3,'U','1611078489935-0cb964de46d6'),
('WORK','M',4,'P','109371'),
('WORK','X',1,'P','3730210'),
('WORK','X',2,'P','4065712'),
('WORK','X',3,'P','1122528'),

-- DELL: XPS, Latitude
('DELL','M',1,'U','1593642632823-8f785ba67e45'),
('DELL','M',2,'U','1593642634315-48f5414c3ad9'),
('DELL','M',3,'U','1593642634402-b0eb5e2eebc9'),
('DELL','M',4,'U','1588872657578-7efd1f1555ed'),
('DELL','M',5,'U','1593642634443-44adaa06623a'),
('DELL','X',1,'P','30555728'),
('DELL','X',2,'P','4065712'),
('DELL','X',3,'P','1122528'),

-- LENOVO: ThinkPad + laptop phổ thông
('LENOVO','M',1,'P','3550482'),
('LENOVO','M',2,'P','109371'),
('LENOVO','M',3,'U','1544099858-75feeb57f01b'),
('LENOVO','M',4,'U','1612831455359-970e23a1e4e9'),
('LENOVO','M',5,'U','1593642634443-44adaa06623a'),
('LENOVO','X',1,'P','4065712'),
('LENOVO','X',2,'P','1122528'),
('LENOVO','X',3,'P','30555728'),

-- ULTRA: ultrabook, mỏng nhẹ
('ULTRA','M',1,'U','1593642632823-8f785ba67e45'),
('ULTRA','M',2,'U','1593642634315-48f5414c3ad9'),
('ULTRA','M',3,'U','1593642634402-b0eb5e2eebc9'),
('ULTRA','M',4,'U','1593642634367-d91a135587b5'),
('ULTRA','M',5,'U','1611078489935-0cb964de46d6'),
('ULTRA','M',6,'U','1618424181497-157f25b6ddd5'),
('ULTRA','X',1,'P','30555728'),
('ULTRA','X',2,'P','4065712'),
('ULTRA','X',3,'P','1122528'),

-- NOTE: laptop phổ thông, văn phòng, netbook
('NOTE','M',1,'P','109371'),
('NOTE','M',2,'U','1593642634443-44adaa06623a'),
('NOTE','M',3,'U','1544099858-75feeb57f01b'),
('NOTE','M',4,'U','1612831455359-970e23a1e4e9'),
('NOTE','M',5,'U','1618424181497-157f25b6ddd5'),
('NOTE','M',6,'U','1611078489935-0cb964de46d6'),
('NOTE','X',1,'P','4065712'),
('NOTE','X',2,'P','1122528'),
('NOTE','X',3,'P','30555728');

-- Kế hoạch: 3 ảnh cho mỗi sản phẩm chưa có ảnh
CREATE TABLE #Plan (
    ProductId    int           NOT NULL,
    ProductName  nvarchar(150) NOT NULL,
    DisplayOrder int           NOT NULL,
    IsMain       bit           NOT NULL,
    Url          nvarchar(255) NOT NULL,
    FileName     nvarchar(255) NOT NULL PRIMARY KEY
);

;WITH P AS (
    SELECT p.Id, p.Name,
        PoolKey = CASE
            WHEN b.Name = N'Apple' OR c.Name = N'MacBook' THEN 'APPLE'
            WHEN c.Name IN (N'Gaming', N'Laptop Gaming') OR b.Name IN (N'MSI', N'Razer') THEN
                 CASE b.Name WHEN N'Lenovo' THEN 'GAMING_LENOVO'
                             WHEN N'Acer'   THEN 'GAMING_ACER'
                             ELSE 'GAMING' END
            WHEN c.Name = N'2 in 1 Convertible' OR b.Name = N'Microsoft' THEN 'CONV'
            WHEN c.Name IN (N'Workstation', N'Laptop Đồ Họa') THEN 'WORK'
            WHEN b.Name = N'Dell'   THEN 'DELL'
            WHEN b.Name = N'Lenovo' THEN 'LENOVO'
            WHEN c.Name IN (N'Ultrabook', N'Laptop Mỏng Nhẹ') THEN 'ULTRA'
            ELSE 'NOTE' END
    FROM dbo.Products p
    LEFT JOIN dbo.Brands b     ON b.Id = p.BrandId
    LEFT JOIN dbo.Categories c ON c.Id = p.CategoryId
    WHERE NOT EXISTS (SELECT 1 FROM dbo.ProductImages pi WHERE pi.ProductId = p.Id)
),
N AS (
    SELECT PoolKey, Kind, COUNT(*) AS Cnt FROM #Pool GROUP BY PoolKey, Kind
)
INSERT INTO #Plan (ProductId, ProductName, DisplayOrder, IsMain, Url, FileName)
SELECT P.Id, P.Name, s.DisplayOrder,
       CASE WHEN s.DisplayOrder = 0 THEN 1 ELSE 0 END,
       pool.Url,
       N'seed-product-' + CAST(P.Id AS nvarchar(20)) + N'-' + CAST(s.DisplayOrder AS nvarchar(2)) + N'.jpg'
FROM P
CROSS APPLY (VALUES (0, 'M', 0), (1, 'M', 1), (2, 'X', 0)) s(DisplayOrder, Kind, Offset)
JOIN N         ON N.PoolKey = P.PoolKey AND N.Kind = s.Kind
JOIN #Pool pool ON pool.PoolKey = P.PoolKey AND pool.Kind = s.Kind
               AND pool.Seq = ((P.Id + s.Offset) % N.Cnt) + 1;

BEGIN TRANSACTION;

DECLARE @Map TABLE (SysFileId int NOT NULL, FileName nvarchar(255) NOT NULL);

INSERT INTO dbo.SysFile (FileName, FilePath, FileUrl, FileType, FileSize, StorageType, UploadedAt, UploadedBy, IsActive)
OUTPUT inserted.Id, inserted.FileName INTO @Map (SysFileId, FileName)
SELECT FileName, Url, Url, N'image/jpeg', 0, N'external', GETDATE(), N'seed', 1
FROM #Plan;

INSERT INTO dbo.ProductImages
    (ProductId, SysFileId, ImageUrl, IsMain, FileType, FileSize, DisplayOrder,
     AltText, Title, CreatedAt, UploadedAt, IsActive, CreatedBy)
SELECT pl.ProductId, m.SysFileId, pl.Url, pl.IsMain, N'image/jpeg', 0, pl.DisplayOrder,
       LEFT(pl.ProductName, 255), LEFT(pl.ProductName, 100), GETDATE(), GETDATE(), 1, N'seed'
FROM #Plan pl
JOIN @Map m ON m.FileName = pl.FileName;

COMMIT TRANSACTION;

SELECT COUNT(DISTINCT ProductId) AS ProductsGotImages, COUNT(*) AS ImagesInserted FROM #Plan;

DROP TABLE #Pool;
DROP TABLE #Plan;
GO
