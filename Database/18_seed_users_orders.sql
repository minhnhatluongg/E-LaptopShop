/* =====================================================================
   18_seed_users_orders.sql — dữ liệu demo "như thật" cho test chức năng
   ---------------------------------------------------------------------
   Tạo:
     - Tài khoản nhân viên: admin / manager / sales / warehouse / support @elaptopshop.com
     - customer@elaptopshop.com: lịch sử mua hàng đủ trạng thái (để test phía khách)
     - 600 khách hàng tên Việt, email @example.com (tên miền dành riêng, không nhận mail thật)
     - Địa chỉ giao hàng, ~13 tháng đơn hàng gần nhất (tăng dần, cao điểm Tết / tựu trường /
       Black Friday), lịch sử trạng thái, thông báo, ví + giao dịch ví, điểm & hạng thành viên,
       phiếu bảo hành, yêu cầu đổi trả, đánh giá, wishlist, giỏ hàng, lịch sử kho, mã giảm giá.
   Mật khẩu mọi tài khoản tạo ở đây: Test@123

   Logic tính giống API:
     - Tổng tiền = SubTotal - (coupon + giảm theo hạng) + VAT 10% + phí ship
       (standard 30k, miễn phí từ 10 triệu; express 50k; free = nhận tại cửa hàng)
     - Điểm = TotalAmount / 1.000 × hệ số hạng lúc giao; lên hạng theo tổng chi tiêu
     - COD / chuyển khoản: IsPaid khi Delivered; ví: trừ tiền lúc đặt, hoàn tiền khi huỷ / hoàn trả
     - Bảo hành 24 tháng sinh khi Delivered; kho trừ lúc đặt, hoàn kho khi huỷ

   Chạy sau 09/10/11/13/17 + Migrations\2026_05_29_Seed_LoyaltyTiers.sql.
   Chạy lại an toàn: nếu đã có Users.CreatedBy = 'seed' thì bỏ qua.
   Thời gian lưu UTC (giống DateTime.UtcNow của API); ngày giờ được sinh theo giờ Việt Nam.
   ===================================================================== */
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF EXISTS (SELECT 1 FROM dbo.Users WHERE CreatedBy = N'seed')
BEGIN
    PRINT N'18_seed_users_orders: dữ liệu demo đã có (Users.CreatedBy = seed), bỏ qua.';
    RETURN;
END;

IF NOT EXISTS (SELECT 1 FROM dbo.Products WHERE IsActive = 1)
    THROW 50001, N'Chưa có sản phẩm. Chạy 09/10/11 trước.', 1;
IF NOT EXISTS (SELECT 1 FROM dbo.Inventories)
    THROW 50002, N'Chưa có tồn kho (Inventories).', 1;
IF NOT EXISTS (SELECT 1 FROM dbo.LoyaltyTiers WHERE IsActive = 1)
    THROW 50003, N'Chưa có LoyaltyTiers. Chạy Migrations\2026_05_29_Seed_LoyaltyTiers.sql trước.', 1;

-- PBKDF2-HMACSHA256, 10000 vòng — đúng định dạng PasswordHasher của API. Mật khẩu: Test@123
DECLARE @Pwd nvarchar(255) = N'PBKDF2:HMACSHA256:10000:/NU5N3FCq1uE68wOQF6w/H+NHajUUlHKbgWDY8xMw5Ip5wWOsF1RxqW15z7abryJ';
DECLARE @Now datetime = DATEADD(MILLISECOND, -DATEPART(MILLISECOND, GETUTCDATE()), GETUTCDATE());
DECLARE @NowVN datetime = DATEADD(HOUR, 7, @Now);
DECLARE @DaysBack int = 395;         -- khoảng thời gian có đơn hàng
DECLARE @CustCount int = 600;        -- số khách hàng ngẫu nhiên (~1/3 chưa mua lần nào)

DECLARE @RoleCustomer int  = (SELECT Id FROM dbo.Roles WHERE Code = N'CUSTOMER');
DECLARE @RoleAdmin int     = (SELECT Id FROM dbo.Roles WHERE Code = N'ADMIN');
DECLARE @RoleManager int   = (SELECT Id FROM dbo.Roles WHERE Code = N'MANAGER');
DECLARE @RoleSales int     = (SELECT Id FROM dbo.Roles WHERE Code = N'SALES');
DECLARE @RoleWarehouse int = (SELECT Id FROM dbo.Roles WHERE Code = N'WAREHOUSE');
DECLARE @RoleSupport int   = (SELECT Id FROM dbo.Roles WHERE Code = N'SUPPORT');
IF @RoleCustomer IS NULL OR @RoleAdmin IS NULL
    THROW 50004, N'Thiếu Roles CUSTOMER / ADMIN.', 1;

/* ---------------------------------------------------------------------
   0. Bảng số + dữ liệu tham chiếu
   --------------------------------------------------------------------- */
SELECT TOP (5000) n = CAST(ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS int)
INTO #N FROM sys.all_objects a CROSS JOIN sys.all_objects b;
CREATE UNIQUE CLUSTERED INDEX IX_N ON #N (n);

CREATE TABLE #Ho (i int IDENTITY PRIMARY KEY, Ho nvarchar(20), HoA varchar(20), W int, CumHi int NULL);
INSERT #Ho (Ho, HoA, W) VALUES
 (N'Nguyễn','nguyen',38),(N'Trần','tran',11),(N'Lê','le',10),(N'Phạm','pham',7),(N'Hoàng','hoang',5),
 (N'Huỳnh','huynh',5),(N'Phan','phan',4),(N'Vũ','vu',4),(N'Võ','vo',4),(N'Đặng','dang',3),(N'Bùi','bui',3),
 (N'Đỗ','do',3),(N'Hồ','ho',2),(N'Ngô','ngo',2),(N'Dương','duong',2),(N'Lý','ly',1);
UPDATE h SET CumHi = x.c FROM #Ho h
JOIN (SELECT i, c = SUM(W) OVER (ORDER BY i ROWS UNBOUNDED PRECEDING) FROM #Ho) x ON x.i = h.i;
DECLARE @HoTotal int = (SELECT SUM(W) FROM #Ho);

CREATE TABLE #Dem (G char(1), Dem nvarchar(20), DemA varchar(20), i int NULL);
INSERT #Dem (G, Dem, DemA) VALUES
 ('M',N'Văn','van'),('M',N'Minh','minh'),('M',N'Quốc','quoc'),('M',N'Đức','duc'),('M',N'Hoàng','hoang'),
 ('M',N'Thanh','thanh'),('M',N'Gia','gia'),('M',N'Hữu','huu'),('M',N'Công','cong'),('M',N'Tuấn','tuan'),
 ('M',N'Anh','anh'),('M',N'Nhật','nhat'),
 ('F',N'Thị','thi'),('F',N'Ngọc','ngoc'),('F',N'Thu','thu'),('F',N'Thanh','thanh'),('F',N'Minh','minh'),
 ('F',N'Phương','phuong'),('F',N'Khánh','khanh'),('F',N'Bảo','bao'),('F',N'Hoài','hoai'),('F',N'Mỹ','my'),
 ('F',N'Kim','kim'),('F',N'Thùy','thuy');
UPDATE d SET i = x.rn FROM #Dem d
JOIN (SELECT Dem, G, rn = ROW_NUMBER() OVER (PARTITION BY G ORDER BY Dem) FROM #Dem) x ON x.G = d.G AND x.Dem = d.Dem;

CREATE TABLE #Ten (G char(1), Ten nvarchar(20), TenA varchar(20), i int NULL);
INSERT #Ten (G, Ten, TenA) VALUES
 ('M',N'An','an'),('M',N'Bảo','bao'),('M',N'Bình','binh'),('M',N'Cường','cuong'),('M',N'Dũng','dung'),
 ('M',N'Duy','duy'),('M',N'Đạt','dat'),('M',N'Đức','duc'),('M',N'Hải','hai'),('M',N'Hiếu','hieu'),
 ('M',N'Hoàng','hoang'),('M',N'Huy','huy'),('M',N'Hùng','hung'),('M',N'Khang','khang'),('M',N'Khoa','khoa'),
 ('M',N'Kiên','kien'),('M',N'Long','long'),('M',N'Lâm','lam'),('M',N'Minh','minh'),('M',N'Nam','nam'),
 ('M',N'Nghĩa','nghia'),('M',N'Phát','phat'),('M',N'Phong','phong'),('M',N'Phúc','phuc'),('M',N'Quân','quan'),
 ('M',N'Quang','quang'),('M',N'Sơn','son'),('M',N'Tài','tai'),('M',N'Thắng','thang'),('M',N'Thành','thanh'),
 ('M',N'Thịnh','thinh'),('M',N'Tiến','tien'),('M',N'Trí','tri'),('M',N'Trung','trung'),('M',N'Tuấn','tuan'),
 ('M',N'Việt','viet'),('M',N'Vinh','vinh'),('M',N'Vũ','vu'),
 ('F',N'Anh','anh'),('F',N'Ánh','anh'),('F',N'Châu','chau'),('F',N'Chi','chi'),('F',N'Diệp','diep'),
 ('F',N'Dung','dung'),('F',N'Duyên','duyen'),('F',N'Giang','giang'),('F',N'Hà','ha'),('F',N'Hân','han'),
 ('F',N'Hạnh','hanh'),('F',N'Hằng','hang'),('F',N'Hiền','hien'),('F',N'Hoa','hoa'),('F',N'Hương','huong'),
 ('F',N'Huyền','huyen'),('F',N'Khánh','khanh'),('F',N'Lan','lan'),('F',N'Linh','linh'),('F',N'Loan','loan'),
 ('F',N'Ly','ly'),('F',N'Mai','mai'),('F',N'My','my'),('F',N'Ngân','ngan'),('F',N'Ngọc','ngoc'),
 ('F',N'Nhi','nhi'),('F',N'Nhung','nhung'),('F',N'Oanh','oanh'),('F',N'Phương','phuong'),('F',N'Quyên','quyen'),
 ('F',N'Quỳnh','quynh'),('F',N'Tâm','tam'),('F',N'Thảo','thao'),('F',N'Thư','thu'),('F',N'Trang','trang'),
 ('F',N'Trâm','tram'),('F',N'Uyên','uyen'),('F',N'Vân','van'),('F',N'Vy','vy'),('F',N'Yến','yen');
UPDATE t SET i = x.rn FROM #Ten t
JOIN (SELECT Ten, G, rn = ROW_NUMBER() OVER (PARTITION BY G ORDER BY Ten) FROM #Ten) x ON x.G = t.G AND x.Ten = t.Ten;

CREATE TABLE #Pre (i int IDENTITY PRIMARY KEY, P varchar(3));
INSERT #Pre (P) VALUES ('090'),('091'),('093'),('094'),('096'),('097'),('098'),('086'),('088'),('089'),
 ('032'),('033'),('034'),('035'),('036'),('037'),('038'),('039'),('070'),('076'),('077'),('078'),('079'),
 ('081'),('082'),('083'),('084'),('085');
DECLARE @PreCnt int = (SELECT COUNT(*) FROM #Pre);

-- Địa chỉ: tỉnh/thành, quận/huyện, phường/xã, 2 tên đường; W = tỉ trọng khách
CREATE TABLE #Loc (i int IDENTITY PRIMARY KEY, City nvarchar(100), District nvarchar(100), Ward nvarchar(100),
                   S1 nvarchar(60), S2 nvarchar(60), W int, CumHi int NULL, IsHN bit);
INSERT #Loc (City, District, Ward, S1, S2, W, IsHN) VALUES
 (N'TP. Hồ Chí Minh',N'Quận 1',N'Phường Bến Nghé',N'Lê Lợi',N'Hai Bà Trưng',4,0),
 (N'TP. Hồ Chí Minh',N'Quận 1',N'Phường Đa Kao',N'Đinh Tiên Hoàng',N'Trần Quang Khải',4,0),
 (N'TP. Hồ Chí Minh',N'Quận 3',N'Phường Võ Thị Sáu',N'Võ Văn Tần',N'Nam Kỳ Khởi Nghĩa',4,0),
 (N'TP. Hồ Chí Minh',N'Quận 5',N'Phường 2',N'Nguyễn Văn Cừ',N'An Dương Vương',4,0),
 (N'TP. Hồ Chí Minh',N'Quận 7',N'Phường Tân Phong',N'Nguyễn Văn Linh',N'Nguyễn Lương Bằng',4,0),
 (N'TP. Hồ Chí Minh',N'Quận 10',N'Phường 12',N'Ba Tháng Hai',N'Sư Vạn Hạnh',4,0),
 (N'TP. Hồ Chí Minh',N'Quận Bình Thạnh',N'Phường 25',N'Điện Biên Phủ',N'Ung Văn Khiêm',4,0),
 (N'TP. Hồ Chí Minh',N'Quận Gò Vấp',N'Phường 10',N'Quang Trung',N'Phan Văn Trị',4,0),
 (N'TP. Hồ Chí Minh',N'Quận Phú Nhuận',N'Phường 9',N'Phan Xích Long',N'Nguyễn Văn Trỗi',4,0),
 (N'TP. Hồ Chí Minh',N'Quận Tân Bình',N'Phường 2',N'Hoàng Văn Thụ',N'Trường Sơn',4,0),
 (N'TP. Hồ Chí Minh',N'TP. Thủ Đức',N'Phường Linh Trung',N'Võ Văn Ngân',N'Kha Vạn Cân',4,0),
 (N'TP. Hồ Chí Minh',N'TP. Thủ Đức',N'Phường Thảo Điền',N'Xuân Thủy',N'Quốc Hương',4,0),
 (N'Hà Nội',N'Quận Cầu Giấy',N'Phường Dịch Vọng Hậu',N'Xuân Thủy',N'Trần Thái Tông',4,1),
 (N'Hà Nội',N'Quận Đống Đa',N'Phường Láng Hạ',N'Láng Hạ',N'Thái Hà',4,1),
 (N'Hà Nội',N'Quận Hai Bà Trưng',N'Phường Bách Khoa',N'Tạ Quang Bửu',N'Đại Cồ Việt',4,1),
 (N'Hà Nội',N'Quận Hoàn Kiếm',N'Phường Hàng Bạc',N'Hàng Bạc',N'Mã Mây',4,1),
 (N'Hà Nội',N'Quận Thanh Xuân',N'Phường Khương Trung',N'Nguyễn Trãi',N'Khương Trung',4,1),
 (N'Hà Nội',N'Quận Nam Từ Liêm',N'Phường Mỹ Đình 1',N'Lê Đức Thọ',N'Nguyễn Hoàng',4,1),
 (N'Hà Nội',N'Quận Ba Đình',N'Phường Kim Mã',N'Kim Mã',N'Liễu Giai',4,1),
 (N'Hà Nội',N'Quận Long Biên',N'Phường Bồ Đề',N'Nguyễn Văn Cừ',N'Hồng Tiến',4,1),
 (N'Đà Nẵng',N'Quận Hải Châu',N'Phường Thạch Thang',N'Lê Duẩn',N'Bạch Đằng',2,0),
 (N'Đà Nẵng',N'Quận Sơn Trà',N'Phường An Hải Bắc',N'Phạm Văn Đồng',N'Ngô Quyền',2,0),
 (N'Cần Thơ',N'Quận Ninh Kiều',N'Phường An Khánh',N'Nguyễn Văn Cừ',N'Trần Hoàng Na',2,0),
 (N'Hải Phòng',N'Quận Lê Chân',N'Phường An Biên',N'Tô Hiệu',N'Mê Linh',2,0),
 (N'Đồng Nai',N'TP. Biên Hòa',N'Phường Tân Hiệp',N'Đồng Khởi',N'Phạm Văn Thuận',2,0),
 (N'Bình Dương',N'TP. Thủ Dầu Một',N'Phường Phú Cường',N'Yersin',N'Bạch Đằng',2,0),
 (N'Khánh Hòa',N'TP. Nha Trang',N'Phường Lộc Thọ',N'Trần Phú',N'Nguyễn Thị Minh Khai',2,0),
 (N'Lâm Đồng',N'TP. Đà Lạt',N'Phường 1',N'Nguyễn Chí Thanh',N'Phan Bội Châu',2,0),
 (N'Nghệ An',N'TP. Vinh',N'Phường Hưng Bình',N'Lê Lợi',N'Nguyễn Văn Cừ',2,0),
 (N'Quảng Ninh',N'TP. Hạ Long',N'Phường Bạch Đằng',N'Lê Thánh Tông',N'Bến Đoan',2,0);
UPDATE l SET CumHi = x.c FROM #Loc l
JOIN (SELECT i, c = SUM(W) OVER (ORDER BY i ROWS UNBOUNDED PRECEDING) FROM #Loc) x ON x.i = l.i;
DECLARE @LocTotal int = (SELECT SUM(W) FROM #Loc);

CREATE TABLE #OrderNote (i int IDENTITY PRIMARY KEY, Txt nvarchar(200));
INSERT #OrderNote (Txt) VALUES
 (N'Giao giờ hành chính giúp em'),(N'Gọi trước khi giao 30 phút'),(N'Xuất hóa đơn VAT cho công ty'),
 (N'Kiểm tra máy kỹ giúp mình trước khi giao'),(N'Giao sau 18h'),(N'Để hàng ở bảo vệ tòa nhà nếu không nghe máy'),
 (N'Mua làm quà, đừng để hóa đơn trong hộp giúp em'),(N'Cài sẵn Office và Unikey giúp mình');
DECLARE @OrderNoteCnt int = (SELECT COUNT(*) FROM #OrderNote);

CREATE TABLE #CancelReason (i int IDENTITY PRIMARY KEY, Txt nvarchar(200));
INSERT #CancelReason (Txt) VALUES
 (N'Khách đổi ý, muốn chọn cấu hình khác'),(N'Khách tìm được nơi bán giá tốt hơn'),
 (N'Khách đặt nhầm sản phẩm'),(N'Không liên lạc được với khách hàng'),
 (N'Khách muốn đổi địa chỉ giao, sẽ đặt lại đơn mới'),(N'Khách không còn nhu cầu');
DECLARE @CancelCnt int = (SELECT COUNT(*) FROM #CancelReason);

CREATE TABLE #ReturnReason (i int IDENTITY PRIMARY KEY, Txt nvarchar(200));
INSERT #ReturnReason (Txt) VALUES
 (N'Màn hình có điểm chết (dead pixel)'),(N'Bàn phím bị liệt một số phím'),
 (N'Máy tự tắt nguồn khi đang sử dụng'),(N'Loa bị rè khi mở âm lượng lớn'),
 (N'Pin sụt nhanh bất thường'),(N'Bản lề lỏng, màn hình bị rung'),
 (N'Cấu hình không đúng như mô tả trên website'),(N'Quạt tản nhiệt kêu to bất thường');
DECLARE @ReturnCnt int = (SELECT COUNT(*) FROM #ReturnReason);

CREATE TABLE #RejectNote (i int IDENTITY PRIMARY KEY, Txt nvarchar(200));
INSERT #RejectNote (Txt) VALUES
 (N'Máy có dấu hiệu rơi vỡ, không thuộc diện đổi trả'),
 (N'Đã quá 7 ngày đổi trả theo chính sách'),
 (N'Kiểm tra không phát hiện lỗi, đã hướng dẫn khách cập nhật BIOS/driver');
DECLARE @RejectCnt int = (SELECT COUNT(*) FROM #RejectNote);

CREATE TABLE #Bank (i int IDENTITY PRIMARY KEY, B nvarchar(30));
INSERT #Bank (B) VALUES (N'Vietcombank'),(N'Techcombank'),(N'MB Bank'),(N'ACB'),(N'BIDV'),(N'VPBank'),(N'TPBank');
DECLARE @BankCnt int = (SELECT COUNT(*) FROM #Bank);

CREATE TABLE #Cmt (Rating int, i int, Txt nvarchar(500));
INSERT #Cmt (Rating, i, Txt) VALUES
 (5,1,N'Máy chạy rất mượt, màn hình đẹp, pin dùng gần hết ngày. Shop giao nhanh, đóng gói cẩn thận.'),
 (5,2,N'Hàng chính hãng, nguyên seal. Nhân viên tư vấn nhiệt tình, sẽ ủng hộ shop dài dài.'),
 (5,3,N'Mua cho con học online, máy nhẹ, bàn phím gõ êm. Rất hài lòng!'),
 (5,4,N'Đúng cấu hình như mô tả, giá tốt hơn nhiều chỗ khác. 5 sao!'),
 (5,5,N'Giao nhanh hơn dự kiến, có gọi điện xác nhận trước. Test máy ổn hết.'),
 (5,6,N'Dùng để code và chạy máy ảo vẫn mát, không thấy giật lag.'),
 (5,7,N'Hiệu năng mạnh, render video nhanh, tản nhiệt tốt. Đáng tiền.'),
 (5,8,N'Màn hình hiển thị màu chuẩn, chỉnh ảnh rất ổn.'),
 (5,9,N'Lần thứ 2 mua ở shop, vẫn hài lòng như lần đầu.'),
 (5,10,N'Shop hỗ trợ cài phần mềm miễn phí, rất chu đáo.'),
 (5,11,N'Pin trâu, sạc nhanh, máy mỏng nhẹ mang đi làm tiện.'),
 (4,1,N'Máy tốt, chạy ổn. Chỉ tiếc là giao chậm hơn hẹn một ngày.'),
 (4,2,N'Cấu hình mạnh nhưng chạy nặng lâu thì quạt hơi ồn.'),
 (4,3,N'Sản phẩm ổn trong tầm giá, loa nghe hơi nhỏ.'),
 (4,4,N'Màn hình đẹp, bàn phím ok, pin tạm được khoảng 5-6 tiếng.'),
 (4,5,N'Hàng chuẩn, đóng gói kỹ. Trừ 1 sao vì hộp ngoài bị móp nhẹ.'),
 (4,6,N'Máy dùng ổn định, webcam hơi tối khi họp online buổi tối.'),
 (4,7,N'Tư vấn nhiệt tình, máy đẹp. Mong shop có thêm quà tặng kèm.'),
 (3,1,N'Máy tạm ổn, nhưng nóng khá nhanh khi chạy tác vụ nặng.'),
 (3,2,N'Pin không được như quảng cáo, dùng khoảng 3 tiếng là hết.'),
 (3,3,N'Giao hàng chậm hơn hẹn 2 ngày, máy thì bình thường.'),
 (3,4,N'Bàn phím hơi nông, gõ lâu bị mỏi tay. Hiệu năng ổn.'),
 (2,1,N'Máy bị lỗi driver wifi phải mang ra bảo hành, mất thời gian.'),
 (2,2,N'Màn hình bị hở sáng nhẹ ở góc dưới.'),
 (2,3,N'Quạt kêu to ngay cả khi chỉ lướt web.'),
 (1,1,N'Máy lỗi màn hình sau 3 ngày sử dụng, đã gửi yêu cầu đổi trả.'),
 (1,2,N'Bàn phím liệt phím ngay khi mở hộp, thất vọng.'),
 (1,3,N'Máy tự tắt liên tục, phải mang đi đổi trả.');

CREATE TABLE #Tier (Id int PRIMARY KEY, Name nvarchar(50), MinSpend decimal(18,2), DiscountPercent decimal(5,2), PointsMultiplier decimal(5,2));
INSERT #Tier SELECT Id, Name, MinSpend, DiscountPercent, PointsMultiplier FROM dbo.LoyaltyTiers WHERE IsActive = 1;

-- Sản phẩm + trọng số bán chạy (mẫu 2025-2026 + phân khúc 12-45 triệu bán nhiều hơn)
CREATE TABLE #P (ProductId int PRIMARY KEY, Name nvarchar(150), Price decimal(18,2), Discount decimal(5,2),
                 InvId int, Stock int, MinStock int, AvgCost decimal(18,2), W float NULL,
                 rHot float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6));
INSERT #P (ProductId, Name, Price, Discount, InvId, Stock, MinStock, AvgCost)
SELECT p.Id, p.Name, p.Price, ISNULL(p.Discount, 0), i.Id, i.CurrentStock, i.MinimumStock, i.AverageCost
FROM dbo.Products p
CROSS APPLY (SELECT TOP 1 Id, CurrentStock, MinimumStock, AverageCost FROM dbo.Inventories WHERE ProductId = p.Id ORDER BY Id) i
WHERE p.IsActive = 1 AND p.Price > 0;
UPDATE p SET W = (CASE WHEN x.rnNew <= 77 THEN 7.0 ELSE 1.0 END)
               * (CASE WHEN p.Price BETWEEN 12000000 AND 45000000 THEN 2.5 WHEN p.Price < 12000000 THEN 1.2 ELSE 1.0 END)
               * (CASE WHEN p.rHot < 0.05 THEN 5.0 ELSE 1.0 END)
FROM #P p JOIN (SELECT ProductId, rnNew = ROW_NUMBER() OVER (ORDER BY ProductId DESC) FROM #P) x ON x.ProductId = p.ProductId;

/* ---------------------------------------------------------------------
   1. Khách hàng (sinh trong bảng tạm)
   --------------------------------------------------------------------- */
CREATE TABLE #UR (n int PRIMARY KEY,
  r1 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r2 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r3 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r4 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r5 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r6 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r7 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r8 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r9 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r10 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r11 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r12 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r13 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r14 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r15 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r16 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r17 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r18 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r19 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r20 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r21 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r22 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r23 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r24 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6));
INSERT #UR (n) SELECT n FROM #N WHERE n <= @CustCount;
INSERT #UR (n) VALUES (0);   -- n = 0: customer@elaptopshop.com

CREATE TABLE #U (
  n int PRIMARY KEY, UserId int NULL, IsTest bit NOT NULL DEFAULT 0, IsNew bit NOT NULL DEFAULT 1,
  G char(1), FirstName nvarchar(50), LastName nvarchar(50), Email nvarchar(100), Phone nvarchar(20),
  Dob date, CreatedAt datetime, LastLoginAt datetime, IsActive bit NOT NULL DEFAULT 1, W float,
  HasWallet bit, Loc int, Loc2 int NULL);

INSERT #U (n, G, FirstName, LastName, Email, Phone, Dob, CreatedAt, W, HasWallet, Loc, Loc2)
SELECT r.n, g.G, h.Ho + N' ' + d.Dem, t.Ten,
       CASE WHEN r.r5 < 0.45 THEN t.TenA + '.' + h.HoA + RIGHT('0' + CAST(YEAR(dob.v) % 100 AS varchar(2)), 2)
            WHEN r.r5 < 0.75 THEN h.HoA + d.DemA + t.TenA + CASE WHEN r.r6 < 0.5 THEN RIGHT('0' + CAST(YEAR(dob.v) % 100 AS varchar(2)), 2) ELSE '' END
            ELSE t.TenA + h.HoA + CAST(r.n % 97 + 3 AS varchar(3)) END + '@example.com',
       pre.P + RIGHT('0000000' + CAST(CAST(r.r7 * 10000000 AS int) AS varchar(7)), 7),
       dob.v,
       DATEADD(MINUTE, -CAST(540.0 * 1440 * POWER(r.r9, 1.15) AS int) - 90, @Now),
       0.4 + 2.6 * POWER(r.r11, 4),     -- đa số mua 1-2 lần, vài khách doanh nghiệp mua nhiều
       CASE WHEN r.r12 < 0.3 THEN 1 ELSE 0 END,
       l1.i,
       CASE WHEN r.r14 < 0.3 THEN l2.i END
FROM #UR r
CROSS APPLY (SELECT G = CASE WHEN r.r1 < 0.58 THEN 'M' ELSE 'F' END) g
CROSS APPLY (SELECT v = DATEADD(DAY, -CAST((18 + 30 * POWER(r.r8, 1.6)) * 365.25 AS int), CAST(@Now AS date))) dob
CROSS APPLY (SELECT TOP 1 Ho, HoA FROM #Ho WHERE CumHi > FLOOR(r.r2 * @HoTotal) ORDER BY CumHi) h
CROSS APPLY (SELECT TOP 1 Dem, DemA FROM #Dem WHERE G = g.G AND i = 1 + FLOOR(r.r3 * (SELECT COUNT(*) FROM #Dem WHERE G = g.G))) d
CROSS APPLY (SELECT TOP 1 Ten, TenA FROM #Ten WHERE G = g.G AND i = 1 + FLOOR(r.r4 * (SELECT COUNT(*) FROM #Ten WHERE G = g.G))) t
CROSS APPLY (SELECT TOP 1 P FROM #Pre WHERE i = 1 + FLOOR(r.r6 * @PreCnt)) pre
CROSS APPLY (SELECT TOP 1 i FROM #Loc WHERE CumHi > FLOOR(r.r13 * @LocTotal) ORDER BY CumHi) l1
CROSS APPLY (SELECT TOP 1 i FROM #Loc WHERE CumHi > FLOOR(r.r15 * @LocTotal) ORDER BY CumHi) l2
WHERE r.n > 0;

-- Email trùng (hiếm) hoặc đã có trong DB → thêm hậu tố
UPDATE u SET Email = REPLACE(u.Email, '@example.com', '.' + CAST(u.n AS varchar(5)) + '@example.com')
FROM #U u
WHERE EXISTS (SELECT 1 FROM #U x WHERE x.Email = u.Email AND x.n < u.n)
   OR EXISTS (SELECT 1 FROM dbo.Users x WHERE x.Email = u.Email);

UPDATE u SET LastLoginAt = DATEADD(MINUTE, CAST(DATEDIFF(MINUTE, u.CreatedAt, @Now) * (1 - POWER(r.r10, 3)) AS int), u.CreatedAt)
FROM #U u JOIN #UR r ON r.n = u.n;
UPDATE #U SET IsActive = 0 WHERE n IN (SELECT TOP 2 n FROM #U WHERE n > 0 ORDER BY NEWID());

-- customer@elaptopshop.com: dùng tài khoản có sẵn (DbInitializer) nếu chưa phát sinh dữ liệu, không thì tạo mới
DECLARE @TestEmail nvarchar(100) = N'customer@elaptopshop.com';
DECLARE @TestId int = (SELECT Id FROM dbo.Users WHERE Email = @TestEmail);
DECLARE @TestUsable bit = 1;
IF @TestId IS NOT NULL AND (EXISTS (SELECT 1 FROM dbo.Orders WHERE UserId = @TestId)
                            OR EXISTS (SELECT 1 FROM dbo.UserAddresses WHERE UserId = @TestId)
                            OR EXISTS (SELECT 1 FROM dbo.UserWallets WHERE UserId = @TestId))
    SET @TestUsable = 0;   -- đã dùng thật rồi, không đụng vào

IF @TestUsable = 1
    INSERT #U (n, UserId, IsTest, IsNew, G, FirstName, LastName, Email, Phone, Dob, CreatedAt, LastLoginAt, W, HasWallet, Loc, Loc2)
    VALUES (0, @TestId, 1, CASE WHEN @TestId IS NULL THEN 1 ELSE 0 END, 'F', N'Nguyễn Thị', N'Mai', @TestEmail, N'0912345678',
            '1995-06-15', DATEADD(DAY, -420, @Now), DATEADD(MINUTE, -45, @Now), 0, 1, 1, 13);

/* ---------------------------------------------------------------------
   2. Mã giảm giá theo mùa (đặt theo lịch thật, tính lùi từ hôm nay)
   --------------------------------------------------------------------- */
DECLARE @Y int = YEAR(@NowVN);
DECLARE @Cp TABLE (Code nvarchar(50), Descr nvarchar(255), DType nvarchar(20), Val decimal(18,2), MinOrder decimal(18,2),
                   MaxDisc decimal(18,2) NULL, UsageLimit int NULL, PerUser int NULL, StartVN datetime, EndVN datetime NULL,
                   Prob float, Prio int);
INSERT @Cp
SELECT N'TETSALE', N'Mừng Tết: giảm 500.000đ cho đơn từ 15 triệu', N'fixed', 500000, 15000000, NULL, 300, 1, s, DATEADD(DAY, 45, s), 0.40, 1
FROM (SELECT s = DATEFROMPARTS(CASE WHEN DATEFROMPARTS(@Y, 1, 15) <= @NowVN THEN @Y ELSE @Y - 1 END, 1, 15)) x
UNION ALL
SELECT N'BACKTOSCHOOL', N'Mùa tựu trường: giảm 5% tối đa 1.000.000đ cho đơn từ 10 triệu', N'percent', 5, 10000000, 1000000, 500, 1, s, DATEADD(DAY, 61, s), 0.40, 1
FROM (SELECT s = DATEFROMPARTS(CASE WHEN DATEFROMPARTS(@Y, 8, 1) <= @NowVN THEN @Y ELSE @Y - 1 END, 8, 1)) x
UNION ALL
SELECT N'BLACKFRIDAY', N'Black Friday: giảm 8% tối đa 2.000.000đ', N'percent', 8, 0, 2000000, 400, 1, s, DATEADD(DAY, 11, s), 0.55, 1
FROM (SELECT s = DATEFROMPARTS(CASE WHEN DATEFROMPARTS(@Y, 11, 20) <= @NowVN THEN @Y ELSE @Y - 1 END, 11, 20)) x
UNION ALL
SELECT N'NOEL', N'Giáng sinh: giảm 300.000đ cho đơn từ 10 triệu', N'fixed', 300000, 10000000, NULL, 300, 1, s, DATEADD(DAY, 22, s), 0.40, 1
FROM (SELECT s = DATEFROMPARTS(CASE WHEN DATEFROMPARTS(@Y, 12, 10) <= @NowVN THEN @Y ELSE @Y - 1 END, 12, 10)) x
UNION ALL
SELECT N'VIP1M', N'Giảm 1.000.000đ cho đơn từ 40 triệu', N'fixed', 1000000, 40000000, NULL, 200, 1,
       CAST(DATEADD(DAY, -200, CAST(@NowVN AS date)) AS datetime), NULL, 0.25, 2;

BEGIN TRANSACTION;

-- WELCOME10 có sẵn lưu DiscountType 'Percent' (hoa) nên CouponService tính ra 0đ → sửa thành 'percent'.
-- Lùi StartsAt để các đơn cũ dùng mã này vẫn hợp lệ theo thời gian.
UPDATE dbo.Coupons
SET DiscountType = N'percent',
    StartsAt = CASE WHEN StartsAt > DATEADD(DAY, -@DaysBack - 30, @Now) THEN DATEADD(DAY, -@DaysBack - 30, @Now) ELSE StartsAt END
WHERE Code = N'WELCOME10';

INSERT dbo.Coupons (Code, Description, DiscountType, DiscountValue, MinOrderAmount, MaxDiscountAmount, UsageLimit,
                    UsageLimitPerUser, UsedCount, StartsAt, EndsAt, IsActive, CreatedAt, CreatedBy)
SELECT c.Code, c.Descr, c.DType, c.Val, c.MinOrder, c.MaxDisc, c.UsageLimit, c.PerUser, 0,
       DATEADD(HOUR, -7, c.StartVN), DATEADD(HOUR, -7, c.EndVN), 1, DATEADD(DAY, -3, DATEADD(HOUR, -7, c.StartVN)), N'seed'
FROM @Cp c WHERE NOT EXISTS (SELECT 1 FROM dbo.Coupons x WHERE x.Code = c.Code);

CREATE TABLE #Coupon (Id int, Code nvarchar(50), DType nvarchar(20), Val decimal(18,2), MinOrder decimal(18,2), MaxDisc decimal(18,2) NULL,
                      StartsAt datetime, EndsAt datetime NULL, Prob float, Prio int, IsWelcome bit);
INSERT #Coupon
SELECT x.Id, x.Code, LOWER(x.DiscountType), x.DiscountValue, x.MinOrderAmount, x.MaxDiscountAmount, x.StartsAt, x.EndsAt,
       ISNULL(c.Prob, 0.45), ISNULL(c.Prio, 9), CASE WHEN x.Code = N'WELCOME10' THEN 1 ELSE 0 END
FROM dbo.Coupons x LEFT JOIN @Cp c ON c.Code = x.Code
WHERE x.IsActive = 1 AND (c.Code IS NOT NULL OR x.Code = N'WELCOME10');

/* ---------------------------------------------------------------------
   3. Users: nhân viên + khách
   --------------------------------------------------------------------- */
DECLARE @Staff TABLE (Email nvarchar(100), FirstName nvarchar(50), LastName nvarchar(50), RoleId int, Phone nvarchar(20),
                      Gender nvarchar(10), Dob date, DaysAgo int);
INSERT @Staff VALUES
 (N'admin@elaptopshop.com',     N'Admin',     N'System', @RoleAdmin,     N'0901234567', N'Male',   '1990-01-01', 560),
 (N'manager@elaptopshop.com',   N'Trần Quốc', N'Bảo',    @RoleManager,   N'0903456789', N'Male',   '1988-04-12', 550),
 (N'sales@elaptopshop.com',     N'Lê Thị',    N'Hồng',   @RoleSales,     N'0934567812', N'Female', '1996-09-03', 520),
 (N'warehouse@elaptopshop.com', N'Phạm Văn',  N'Tùng',   @RoleWarehouse, N'0978123456', N'Male',   '1993-11-21', 500),
 (N'support@elaptopshop.com',   N'Võ Ngọc',   N'Trâm',   @RoleSupport,   N'0907654321', N'Female', '1998-02-14', 480);

INSERT dbo.Users (FirstName, LastName, Email, PasswordHash, Phone, RoleId, IsActive, EmailConfirmed, Gender, DateOfBirth,
                  CreatedAt, LastLoginAt, LoginAttempts, IsLocked, CreatedBy)
SELECT s.FirstName, s.LastName, s.Email, @Pwd, s.Phone, s.RoleId, 1, 1, s.Gender, s.Dob,
       DATEADD(DAY, -s.DaysAgo, @Now), DATEADD(MINUTE, -CAST(ABS(CHECKSUM(NEWID()) % 2000) AS int), @Now), 0, 0, N'seed'
FROM @Staff s
WHERE s.RoleId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.Users u WHERE u.Email = s.Email)
ORDER BY s.DaysAgo DESC;

DECLARE @AdminId int     = (SELECT Id FROM dbo.Users WHERE Email = N'admin@elaptopshop.com');
DECLARE @SalesId int     = ISNULL((SELECT Id FROM dbo.Users WHERE Email = N'sales@elaptopshop.com'), @AdminId);
DECLARE @WarehouseId int = ISNULL((SELECT Id FROM dbo.Users WHERE Email = N'warehouse@elaptopshop.com'), @AdminId);
DECLARE @SupportEmail nvarchar(100) = CASE WHEN EXISTS (SELECT 1 FROM dbo.Users WHERE Email = N'support@elaptopshop.com')
                                           THEN N'support@elaptopshop.com' ELSE N'admin@elaptopshop.com' END;
DECLARE @SupportId int   = (SELECT Id FROM dbo.Users WHERE Email = @SupportEmail);

INSERT dbo.Users (FirstName, LastName, Email, PasswordHash, Phone, RoleId, IsActive, EmailConfirmed, Gender, DateOfBirth,
                  CreatedAt, LastLoginAt, LoginAttempts, IsLocked, CreatedBy)
SELECT FirstName, LastName, Email, @Pwd, Phone, @RoleCustomer, IsActive, 1, CASE G WHEN 'M' THEN N'Male' ELSE N'Female' END,
       Dob, CreatedAt, LastLoginAt, 0, 0, N'seed'
FROM #U WHERE IsNew = 1
ORDER BY CreatedAt;     -- Id tăng theo ngày đăng ký

UPDATE u SET UserId = x.Id FROM #U u JOIN dbo.Users x ON x.Email = u.Email WHERE u.UserId IS NULL;
IF @TestUsable = 1 AND @TestId IS NOT NULL
BEGIN
    -- tài khoản do DbInitializer tạo: giữ tên/sđt, chỉ lùi ngày đăng ký cho khớp lịch sử đơn
    UPDATE u SET FirstName = x.FirstName, LastName = x.LastName, Phone = ISNULL(x.Phone, u.Phone)
    FROM #U u JOIN dbo.Users x ON x.Id = u.UserId WHERE u.n = 0;
    UPDATE dbo.Users SET CreatedAt = (SELECT CreatedAt FROM #U WHERE n = 0) WHERE Id = @TestId;
END;

/* ---------------------------------------------------------------------
   4. Địa chỉ giao hàng (1 mặc định + 30% có thêm địa chỉ công ty)
   --------------------------------------------------------------------- */
CREATE TABLE #A (UserN int, UserId int, IsDefault bit, AddrLine nvarchar(255), City nvarchar(100), District nvarchar(100),
                 Ward nvarchar(100), FullName nvarchar(100), Phone nvarchar(20), CreatedAt datetime, AddressId int NULL);
INSERT #A (UserN, UserId, IsDefault, AddrLine, City, District, Ward, FullName, Phone, CreatedAt)
SELECT u.n, u.UserId, 1,
       CASE WHEN l.IsHN = 1 THEN N'Số ' + CAST(1 + CAST(r.r16 * 180 AS int) AS nvarchar(5)) + N' ngõ ' + CAST(2 + CAST(r.r17 * 150 AS int) AS nvarchar(5)) + N' '
            ELSE CAST(1 + CAST(r.r16 * 450 AS int) AS nvarchar(5)) + CASE WHEN r.r17 < 0.4 THEN N'/' + CAST(1 + CAST(r.r17 * 40 AS int) AS nvarchar(5)) ELSE N'' END + N' ' END
       + CASE WHEN r.r18 < 0.5 THEN l.S1 ELSE l.S2 END,
       l.City, l.District, l.Ward, u.FirstName + N' ' + u.LastName, u.Phone,
       DATEADD(MINUTE, 3 + CAST(r.r19 * 20 AS int), u.CreatedAt)
FROM #U u JOIN #UR r ON r.n = u.n JOIN #Loc l ON l.i = u.Loc
UNION ALL
SELECT u.n, u.UserId, 0,
       N'Tầng ' + CAST(2 + CAST(r.r20 * 18 AS int) AS nvarchar(3)) + N', ' + CAST(10 + CAST(r.r21 * 300 AS int) AS nvarchar(5)) + N' '
       + CASE WHEN r.r22 < 0.5 THEN l.S1 ELSE l.S2 END,
       l.City, l.District, l.Ward, u.FirstName + N' ' + u.LastName, u.Phone,
       DATEADD(MINUTE, CAST(r.r23 * CASE WHEN DATEDIFF(MINUTE, u.CreatedAt, @Now) > 86400 THEN 86400 ELSE DATEDIFF(MINUTE, u.CreatedAt, @Now) END AS int), u.CreatedAt)
FROM #U u JOIN #UR r ON r.n = u.n JOIN #Loc l ON l.i = u.Loc2
WHERE u.Loc2 IS NOT NULL;

INSERT dbo.UserAddresses (UserId, FullName, Phone, AddressLine, City, District, Ward, IsDefault, CountryCode, CreatedAt, IsDeleted)
SELECT UserId, FullName, Phone, AddrLine, City, District, Ward, IsDefault, N'VN', CreatedAt, 0
FROM #A ORDER BY CreatedAt;
UPDATE a SET AddressId = x.Id FROM #A a
CROSS APPLY (SELECT TOP 1 Id FROM dbo.UserAddresses x WHERE x.UserId = a.UserId AND x.IsDefault = a.IsDefault ORDER BY Id DESC) x;

/* ---------------------------------------------------------------------
   5. Khung đơn hàng: số đơn mỗi ngày tăng dần + mùa vụ + cuối tuần
   --------------------------------------------------------------------- */
CREATE TABLE #D (d date PRIMARY KEY, Cnt int);
INSERT #D (d, Cnt)
SELECT x.d,
       CAST(FLOOR((1.0 + 1.3 * x.idx / @DaysBack)
            * CASE MONTH(x.d) WHEN 1 THEN 1.25 WHEN 2 THEN 0.85 WHEN 3 THEN 0.9 WHEN 4 THEN 0.95 WHEN 5 THEN 1.0
                              WHEN 6 THEN 1.05 WHEN 7 THEN 1.1 WHEN 8 THEN 1.45 WHEN 9 THEN 1.3 WHEN 10 THEN 1.0
                              WHEN 11 THEN CASE WHEN DAY(x.d) BETWEEN 20 AND 30 THEN 2.2 ELSE 1.1 END ELSE 1.25 END
            * CASE WHEN DATEDIFF(DAY, '19000101', x.d) % 7 >= 5 THEN 1.2 ELSE 1.0 END
            + ABS(CHECKSUM(NEWID()) % 1000000) / 1e6) AS int)
FROM (SELECT d = DATEADD(DAY, n - 1, DATEADD(DAY, -@DaysBack, CAST(@NowVN AS date))), idx = n - 1
      FROM #N WHERE n <= @DaysBack + 1) x;

CREATE TABLE #OD (Id int IDENTITY PRIMARY KEY, OrderDate datetime);
INSERT #OD (OrderDate)   -- 8:00–23:00 giờ VN, lưu UTC
SELECT DATEADD(HOUR, -7, DATEADD(MINUTE, 480 + ABS(CHECKSUM(NEWID()) % 900), CAST(d.d AS datetime)))
FROM #D d JOIN #N k ON k.n <= d.Cnt;
DELETE #OD WHERE OrderDate > DATEADD(MINUTE, -20, @Now);

CREATE TABLE #O (
  Tmp int IDENTITY PRIMARY KEY, Seq int NULL, UserN int, UserId int, AddressId int NULL, OrderDate datetime,
  Target varchar(12) NULL, ItemCount int NULL, PayMethod nvarchar(20) NULL, ShipMethod nvarchar(20) NULL,
  Outcome varchar(10) NULL, CancelStage varchar(12) NULL,
  tConfirm datetime NULL, tProcess datetime NULL, tShip datetime NULL, tDeliver datetime NULL, tComplete datetime NULL,
  tCancel datetime NULL, tReq datetime NULL, tApprove datetime NULL, tRefund datetime NULL,
  SubTotal decimal(18,2) NULL, TierPct decimal(5,2) NULL, CouponCode nvarchar(50) NULL, CouponDisc decimal(18,2) NULL,
  Discount decimal(18,2) NULL, Tax decimal(18,2) NULL, ShipFee decimal(18,2) NULL, Total decimal(18,2) NULL,
  Status nvarchar(20) NULL, UpdatedAt datetime NULL, UpdatedBy nvarchar(100) NULL,
  OrderNumber nvarchar(50) NULL, OrderId int NULL, Carrier nvarchar(30) NULL, Tracking nvarchar(50) NULL,
  CancelReason nvarchar(255) NULL, Notes nvarchar(500) NULL, RrId int NULL,
  r1 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r2 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r3 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r4 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r5 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r6 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r7 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r8 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r9 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r10 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r11 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r12 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r13 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r14 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r15 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r16 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r17 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r18 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r19 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r20 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r21 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), r22 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  r23 float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6));

-- Mỗi đơn chọn 1 khách đã đăng ký trước đó; khách có W cao mua nhiều lần hơn
INSERT #O (UserN, UserId, OrderDate)
SELECT pick.n, pick.UserId, od.OrderDate
FROM #OD od
CROSS APPLY (SELECT TOP 1 u.n, u.UserId FROM #U u
             WHERE u.IsTest = 0 AND u.CreatedAt < DATEADD(MINUTE, -30, od.OrderDate)
             ORDER BY -LOG((ABS(CHECKSUM(NEWID(), od.Id) % 1000000) + 0.5) / 1e6) / u.W) pick;   -- od.Id: bắt tính lại mỗi dòng

-- Đơn của customer@elaptopshop.com: đủ các trạng thái để test
IF @TestUsable = 1
    INSERT #O (UserN, UserId, OrderDate, Target, ItemCount, PayMethod, ShipMethod, Outcome, CancelStage)
    SELECT 0, (SELECT UserId FROM #U WHERE n = 0), DATEADD(MINUTE, -v.Mins, @Now), v.Target, 1, v.Pay, v.Ship, v.Outcome, v.Stage
    FROM (VALUES (330 * 1440 + 200, NULL,        N'COD',    N'standard', 'Completed', NULL),
                 (250 * 1440 + 700, NULL,        N'bank',   N'express',  'Completed', NULL),
                 (190 * 1440 + 300, NULL,        N'wallet', N'standard', 'Completed', NULL),
                 (150 * 1440 + 900, NULL,        N'bank',   N'standard', 'Cancelled', 'Pending'),
                 ( 95 * 1440 + 100, NULL,        N'wallet', N'standard', 'Refunded',  NULL),
                 ( 45 * 1440 + 500, NULL,        N'COD',    N'free',     'Completed', NULL),
                 ( 10 * 1440 + 400, 'Delivered', N'wallet', N'standard', 'Delivered', NULL),
                 (  2 * 1440 + 600, 'Shipped',   N'COD',    N'express',  'Completed', NULL),
                 (            180,  'Pending',   N'bank',   N'standard', 'Completed', NULL)
         ) v (Mins, Target, Pay, Ship, Outcome, Stage);

UPDATE o SET Seq = x.rn FROM #O o JOIN (SELECT Tmp, rn = ROW_NUMBER() OVER (ORDER BY OrderDate, Tmp) FROM #O) x ON x.Tmp = o.Tmp;
CREATE INDEX IX_O_UserSeq ON #O (UserN, Seq) INCLUDE (tDeliver, Total, CouponCode);

UPDATE o SET
  ItemCount  = CASE WHEN o.r1 < 0.88 THEN 1 WHEN o.r1 < 0.98 THEN 2 ELSE 3 END,
  PayMethod  = CASE WHEN u.HasWallet = 1 AND o.r2 < 0.45 THEN N'wallet' WHEN o.r3 < 0.62 THEN N'COD' ELSE N'bank' END,
  ShipMethod = CASE WHEN o.r4 < 0.72 THEN N'standard' WHEN o.r4 < 0.90 THEN N'express' ELSE N'free' END,
  Outcome    = CASE WHEN o.r5 < 0.090 THEN 'Cancelled' WHEN o.r5 < 0.105 THEN 'Returned' WHEN o.r5 < 0.125 THEN 'Refunded'
                    WHEN o.r5 < 0.225 THEN 'Delivered' ELSE 'Completed' END,
  CancelStage = CASE WHEN o.r6 < 0.5 THEN 'Pending' WHEN o.r6 < 0.8 THEN 'Confirmed' ELSE 'Processing' END
FROM #O o JOIN #U u ON u.n = o.UserN
WHERE o.UserN <> 0;

UPDATE o SET AddressId = ISNULL(CASE WHEN o.r20 < 0.3 THEN a2.AddressId END, a1.AddressId)
FROM #O o
JOIN #A a1 ON a1.UserN = o.UserN AND a1.IsDefault = 1
LEFT JOIN #A a2 ON a2.UserN = o.UserN AND a2.IsDefault = 0 AND a2.CreatedAt < o.OrderDate;

/* Dòng thời gian: xác nhận → xử lý → giao vận → đã giao → hoàn thành (hoặc huỷ / trả hàng) */
UPDATE #O SET tConfirm = DATEADD(MINUTE, 15 + CAST(1440 * POWER(r7, 1.5) AS int), OrderDate)
WHERE NOT (Outcome = 'Cancelled' AND CancelStage = 'Pending');
UPDATE #O SET tProcess = DATEADD(MINUTE, 30 + CAST(1440 * POWER(r8, 1.5) AS int), tConfirm)
WHERE tConfirm IS NOT NULL AND NOT (Outcome = 'Cancelled' AND CancelStage = 'Confirmed');
UPDATE #O SET tShip = DATEADD(MINUTE, 60 + CAST(1800 * r9 AS int), tProcess)
WHERE tProcess IS NOT NULL AND Outcome <> 'Cancelled' AND ShipMethod <> N'free';
UPDATE #O SET tDeliver = CASE WHEN ShipMethod = N'free'    THEN DATEADD(MINUTE, 120 + CAST(2700 * r10 AS int), tProcess)
                              WHEN ShipMethod = N'express' THEN DATEADD(MINUTE, 180 + CAST(1020 * r10 AS int), tShip)
                              ELSE DATEADD(MINUTE, 1200 + CAST(3600 * r10 AS int), tShip) END
WHERE tProcess IS NOT NULL AND Outcome <> 'Cancelled';
UPDATE #O SET tComplete = DATEADD(MINUTE, 1440 + CAST(8640 * r11 AS int), tDeliver) WHERE Outcome = 'Completed';
UPDATE #O SET tCancel = DATEADD(MINUTE, 10 + CAST(CASE CancelStage WHEN 'Pending' THEN 1200 WHEN 'Confirmed' THEN 600 ELSE 480 END * r12 AS int),
                                CASE CancelStage WHEN 'Pending' THEN OrderDate WHEN 'Confirmed' THEN tConfirm ELSE tProcess END)
WHERE Outcome = 'Cancelled';
UPDATE #O SET tReq = DATEADD(MINUTE, 1440 + CAST(7200 * r13 AS int), tDeliver) WHERE Outcome IN ('Returned', 'Refunded');
UPDATE #O SET tApprove = DATEADD(MINUTE, 360 + CAST(2520 * r14 AS int), tReq) WHERE tReq IS NOT NULL;
UPDATE #O SET tRefund = DATEADD(MINUTE, 1440 + CAST(4320 * r15 AS int), tApprove) WHERE Outcome = 'Refunded';

-- Ép trạng thái hiện tại cho các đơn mẫu của customer@
UPDATE #O SET tConfirm = DATEADD(HOUR, 2, @Now), tProcess = NULL, tShip = NULL, tDeliver = NULL, tComplete = NULL
WHERE Target = 'Pending';
UPDATE #O SET tConfirm = DATEADD(HOUR, 1, OrderDate), tProcess = DATEADD(HOUR, 3, OrderDate), tShip = DATEADD(HOUR, 20, OrderDate),
              tDeliver = DATEADD(HOUR, 18, @Now), tComplete = NULL
WHERE Target = 'Shipped';
UPDATE #O SET tConfirm = DATEADD(HOUR, 2, OrderDate), tProcess = DATEADD(HOUR, 6, OrderDate), tShip = DATEADD(HOUR, 26, OrderDate),
              tDeliver = DATEADD(DAY, 3, OrderDate), tComplete = NULL
WHERE Target = 'Delivered';

UPDATE #O SET
  Carrier  = CASE WHEN ShipMethod = N'free' THEN NULL WHEN r19 < 0.6 THEN N'GHN' WHEN r19 < 0.85 THEN N'GHTK' ELSE N'Viettel Post' END,
  Notes    = CASE WHEN r17 < 0.15 THEN (SELECT Txt FROM #OrderNote WHERE i = 1 + FLOOR(r17 / 0.15 * @OrderNoteCnt)) END,
  CancelReason = CASE WHEN Outcome <> 'Cancelled' THEN NULL
                      WHEN PayMethod = N'bank' AND CancelStage = 'Pending' AND r18 < 0.6 THEN N'Quá hạn thanh toán chuyển khoản'
                      ELSE (SELECT Txt FROM #CancelReason WHERE i = 1 + FLOOR(r18 * @CancelCnt)) END;
UPDATE #O SET Tracking = CASE Carrier
                           WHEN N'GHN'  THEN 'GHN' + LEFT(REPLACE(CAST(NEWID() AS varchar(36)), '-', ''), 8)
                           WHEN N'GHTK' THEN 'S' + RIGHT('00000000' + CAST(ABS(CHECKSUM(NEWID()) % 100000000) AS varchar(8)), 8) + '.SG01'
                           ELSE 'VTP' + RIGHT('000000000' + CAST(ABS(CHECKSUM(NEWID()) % 1000000000) AS varchar(9)), 9) END
WHERE Carrier IS NOT NULL;

/* Sự kiện đổi trạng thái (OrderHistories + thông báo) — chỉ những gì đã xảy ra tới hiện tại */
CREATE TABLE #Ev (Tmp int, OldS nvarchar(20), NewS nvarchar(20), At datetime, ByUser nvarchar(100));
INSERT #Ev SELECT Tmp, N'Pending', N'Confirmed', tConfirm, CAST(@SalesId AS nvarchar(20)) FROM #O WHERE tConfirm <= @Now;
INSERT #Ev SELECT Tmp, N'Confirmed', N'Processing', tProcess, CAST(@WarehouseId AS nvarchar(20)) FROM #O WHERE tProcess <= @Now;
INSERT #Ev SELECT Tmp, N'Processing', N'Shipped', tShip, CAST(@WarehouseId AS nvarchar(20)) FROM #O WHERE tShip <= @Now;
INSERT #Ev SELECT Tmp, CASE WHEN ShipMethod = N'free' THEN N'Processing' ELSE N'Shipped' END, N'Delivered', tDeliver,
                  CAST(@WarehouseId AS nvarchar(20)) FROM #O WHERE tDeliver <= @Now;
INSERT #Ev SELECT Tmp, N'Delivered', N'Completed', tComplete, CAST(@AdminId AS nvarchar(20)) FROM #O WHERE tComplete <= @Now;
INSERT #Ev SELECT Tmp, CAST(CancelStage AS nvarchar(20)), N'Cancelled', tCancel,
                  CAST(CASE WHEN r18 < 0.5 THEN @SalesId ELSE @AdminId END AS nvarchar(20)) FROM #O WHERE tCancel <= @Now;
INSERT #Ev SELECT Tmp, N'Delivered', N'Returned', DATEADD(MINUTE, 30, tApprove), CAST(@SupportId AS nvarchar(20))
           FROM #O WHERE DATEADD(MINUTE, 30, tApprove) <= @Now;
INSERT #Ev SELECT Tmp, N'Returned', N'Refunded', DATEADD(MINUTE, 30, tRefund), CAST(@AdminId AS nvarchar(20))
           FROM #O WHERE DATEADD(MINUTE, 30, tRefund) <= @Now;

UPDATE o SET Status = ISNULL(le.NewS, N'Pending'), UpdatedAt = le.At, UpdatedBy = le.ByUser
FROM #O o OUTER APPLY (SELECT TOP 1 NewS, At, ByUser FROM #Ev e WHERE e.Tmp = o.Tmp ORDER BY At DESC) le;

/* ---------------------------------------------------------------------
   6. Sản phẩm trong đơn (chọn theo trọng số, không trùng trong 1 đơn)
   --------------------------------------------------------------------- */
CREATE TABLE #OI (Tmp int, ProductId int, Qty int NULL, UnitPrice decimal(18,2), DiscountPercent decimal(18,2), ItemId int NULL,
  rQ float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), rRev float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  rRate float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6), rCmt float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6),
  rRevT float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6));
INSERT #OI (Tmp, ProductId, UnitPrice, DiscountPercent)
SELECT o.Tmp, p.ProductId, p.Price, p.Discount
FROM #O o
CROSS APPLY (SELECT TOP (o.ItemCount) ProductId, Price, Discount FROM #P
             ORDER BY -LOG((ABS(CHECKSUM(NEWID(), o.Tmp) % 1000000) + 0.5) / 1e6) / W) p;   -- o.Tmp: tránh SQL Server cache kết quả theo ItemCount
UPDATE #OI SET Qty = CASE WHEN rQ < 0.04 THEN 2 ELSE 1 END;

UPDATE o SET SubTotal = x.s FROM #O o JOIN (SELECT Tmp, s = SUM(UnitPrice * Qty) FROM #OI GROUP BY Tmp) x ON x.Tmp = o.Tmp;

/* ---------------------------------------------------------------------
   7. Tính tiền từng đơn theo thứ tự thời gian (hạng thành viên & coupon phụ thuộc đơn trước)
   --------------------------------------------------------------------- */
DECLARE @i int = 1, @max int = (SELECT MAX(Seq) FROM #O);
DECLARE @u int, @od datetime, @sub decimal(18,2), @rc float, @ship nvarchar(20), @spend decimal(18,2), @pct decimal(5,2),
        @code nvarchar(50), @cdisc decimal(18,2), @tdisc decimal(18,2), @disc decimal(18,2), @tax decimal(18,2), @fee decimal(18,2);
WHILE @i <= @max
BEGIN
    SELECT @u = UserN, @od = OrderDate, @sub = SubTotal, @rc = r16, @ship = ShipMethod FROM #O WHERE Seq = @i;

    SELECT @spend = ISNULL(SUM(Total), 0) FROM #O WHERE UserN = @u AND Seq < @i AND tDeliver <= @od;
    SET @pct = 0;
    IF EXISTS (SELECT 1 FROM #O WHERE UserN = @u AND Seq < @i AND tDeliver <= @od)   -- đã có UserLoyalty
        SELECT TOP 1 @pct = DiscountPercent FROM #Tier WHERE MinSpend <= @spend ORDER BY MinSpend DESC;

    SET @code = NULL; SET @cdisc = 0;
    SELECT TOP 1 @code = c.Code,
           @cdisc = CASE WHEN x.raw > @sub THEN @sub ELSE x.raw END
    FROM #Coupon c
    CROSS APPLY (SELECT raw0 = CASE c.DType WHEN N'percent' THEN @sub * c.Val / 100 WHEN N'fixed' THEN c.Val ELSE 0 END) r0
    CROSS APPLY (SELECT raw = ROUND(CASE WHEN c.MaxDisc IS NOT NULL AND r0.raw0 > c.MaxDisc THEN c.MaxDisc ELSE r0.raw0 END, 2)) x
    WHERE c.IsWelcome = 0 AND @od >= c.StartsAt AND (c.EndsAt IS NULL OR @od < c.EndsAt) AND @sub >= c.MinOrder AND @rc < c.Prob
      AND NOT EXISTS (SELECT 1 FROM #O p WHERE p.UserN = @u AND p.Seq < @i AND p.CouponCode = c.Code)
    ORDER BY c.Prio, c.Val DESC;

    IF @code IS NULL AND @rc < 0.45
       AND EXISTS (SELECT 1 FROM #O p WHERE p.UserN = @u AND p.Seq < @i AND p.tDeliver <= @od)          -- đã nhận WELCOME10
       AND NOT EXISTS (SELECT 1 FROM #O p WHERE p.UserN = @u AND p.Seq < @i AND p.CouponCode = N'WELCOME10')
        SELECT TOP 1 @code = c.Code,
               @cdisc = ROUND(CASE WHEN c.MaxDisc IS NOT NULL AND @sub * c.Val / 100 > c.MaxDisc THEN c.MaxDisc ELSE @sub * c.Val / 100 END, 2)
        FROM #Coupon c
        WHERE c.IsWelcome = 1 AND c.DType = N'percent' AND @od >= c.StartsAt AND (c.EndsAt IS NULL OR @od < c.EndsAt) AND @sub >= c.MinOrder;

    SET @tdisc = ROUND(@sub * @pct / 100, 0);
    SET @disc = @cdisc + @tdisc;
    IF @disc > @sub SET @disc = @sub;
    SET @tax = ROUND((@sub - @disc) * 0.1, 2);
    SET @fee = CASE @ship WHEN N'express' THEN 50000 WHEN N'free' THEN 0
                          ELSE CASE WHEN @sub >= 10000000 THEN 0 ELSE 30000 END END;

    UPDATE #O SET TierPct = @pct, CouponCode = @code, CouponDisc = @cdisc, Discount = @disc, Tax = @tax, ShipFee = @fee,
                  Total = @sub - @disc + @tax + @fee
    WHERE Seq = @i;
    SET @i += 1;
END;

UPDATE #O SET OrderNumber = 'ORD' + CONVERT(char(8), OrderDate, 112) + REPLACE(CONVERT(char(5), OrderDate, 108), ':', '')
                          + CAST(10000 + (Seq * 7919 + 4321) % 89999 AS varchar(5));

/* ---------------------------------------------------------------------
   8. Ghi Orders + OrderItems + OrderHistories
   --------------------------------------------------------------------- */
INSERT dbo.Orders (OrderNumber, UserId, ShippingAddressId, OrderDate, Status, SubTotal, DiscountAmount, DiscountCode, TaxAmount,
                   ShippingFee, TotalAmount, ShippingMethod, PaymentMethod, IsPaid, PaidDate, Notes, TrackingNumber, CancelReason,
                   EstimatedDelivery, CreatedAt, UpdatedAt, CreatedBy, UpdatedBy)
SELECT OrderNumber, UserId, AddressId, OrderDate, Status, SubTotal, Discount, CouponCode, Tax, ShipFee, Total, ShipMethod, PayMethod,
       CASE WHEN PayMethod = N'wallet' OR tDeliver <= @Now THEN 1 ELSE 0 END,
       CASE WHEN PayMethod <> N'wallet' AND tDeliver <= @Now THEN tDeliver END,
       Notes,
       CASE WHEN tShip <= @Now THEN Tracking END,
       CASE WHEN Status = N'Cancelled' THEN CancelReason END,
       CASE WHEN tShip <= @Now THEN DATEADD(DAY, CASE ShipMethod WHEN N'express' THEN 1 ELSE 3 END, tShip) END,
       OrderDate, UpdatedAt, CAST(UserId AS nvarchar(20)), UpdatedBy
FROM #O ORDER BY Seq;
UPDATE o SET OrderId = x.Id FROM #O o JOIN dbo.Orders x ON x.OrderNumber = o.OrderNumber;

INSERT dbo.OrderItems (OrderId, ProductId, Quantity, UnitPrice, CostPrice, DiscountAmount, DiscountPercent, TaxAmount, SubTotal, Status)
SELECT o.OrderId, i.ProductId, i.Qty, i.UnitPrice, 0, 0, i.DiscountPercent, 0, i.UnitPrice * i.Qty,
       CASE o.Status WHEN N'Confirmed' THEN N'Confirmed' WHEN N'Processing' THEN N'Confirmed' WHEN N'Shipped' THEN N'Shipped'
                     WHEN N'Delivered' THEN N'Delivered' WHEN N'Completed' THEN N'Delivered' WHEN N'Returned' THEN N'Returned'
                     ELSE N'Pending' END       -- giống UpdateOrderStatusCommandHandler.MapOrderStatusToItemStatus
FROM #OI i JOIN #O o ON o.Tmp = i.Tmp
ORDER BY o.Seq, i.UnitPrice DESC;
UPDATE i SET ItemId = x.Id FROM #OI i JOIN #O o ON o.Tmp = i.Tmp
JOIN dbo.OrderItems x ON x.OrderId = o.OrderId AND x.ProductId = i.ProductId;

INSERT dbo.OrderHistories (OrderId, OldStatus, NewStatus, ChangedAt, ChangedBy)
SELECT o.OrderId, e.OldS, e.NewS, e.At, e.ByUser FROM #Ev e JOIN #O o ON o.Tmp = e.Tmp ORDER BY e.At;

/* ---------------------------------------------------------------------
   9. Mã giảm giá đã dùng
   --------------------------------------------------------------------- */
INSERT dbo.CouponUsages (CouponId, UserId, OrderId, AmountSaved, UsedAt)
SELECT c.Id, o.UserId, o.OrderId, o.CouponDisc, o.OrderDate
FROM #O o JOIN #Coupon c ON c.Code = o.CouponCode ORDER BY o.Seq;
UPDATE c SET UsedCount = c.UsedCount + x.cnt
FROM dbo.Coupons c JOIN (SELECT CouponCode, cnt = COUNT(*) FROM #O WHERE CouponCode IS NOT NULL GROUP BY CouponCode) x ON x.CouponCode = c.Code;

/* ---------------------------------------------------------------------
   10. Yêu cầu đổi trả
   --------------------------------------------------------------------- */
CREATE TABLE #RR (Tmp int, OrderId int, ItemId int, UserId int, Reason nvarchar(255), Status nvarchar(20), RequestedAt datetime,
                  ResolvedAt datetime NULL, ResolvedBy nvarchar(100) NULL, Notes nvarchar(500) NULL, RrId int NULL);
-- Trả hàng đã duyệt / hoàn tiền
INSERT #RR (Tmp, OrderId, ItemId, UserId, Reason, Status, RequestedAt, ResolvedAt, ResolvedBy, Notes)
SELECT o.Tmp, o.OrderId, fi.ItemId, o.UserId, (SELECT Txt FROM #ReturnReason WHERE i = 1 + FLOOR(o.r21 * @ReturnCnt)),
       CASE WHEN o.tRefund <= @Now THEN N'Refunded' WHEN o.tApprove <= @Now THEN N'Approved' ELSE N'Pending' END,
       o.tReq,
       CASE WHEN o.tRefund <= @Now THEN o.tRefund WHEN o.tApprove <= @Now THEN o.tApprove END,
       CASE WHEN o.tApprove <= @Now THEN @SupportEmail END,
       CASE WHEN o.tRefund <= @Now THEN CASE WHEN o.PayMethod = N'wallet' THEN N'Đã nhận lại máy, hoàn tiền vào ví LaptopShop'
                                             ELSE N'Đã nhận lại máy, hoàn tiền qua chuyển khoản' END
            WHEN o.tApprove <= @Now THEN N'Đã kiểm tra, lỗi đúng như mô tả. Chờ hoàn tiền' END
FROM #O o
CROSS APPLY (SELECT TOP 1 i.ItemId FROM #OI i WHERE i.Tmp = o.Tmp ORDER BY i.UnitPrice DESC) fi
WHERE o.tReq <= @Now;
-- Yêu cầu bị từ chối (đơn đã hoàn thành) và yêu cầu mới đang chờ
INSERT #RR (Tmp, OrderId, ItemId, UserId, Reason, Status, RequestedAt, ResolvedAt, ResolvedBy, Notes)
SELECT o.Tmp, o.OrderId, fi.ItemId, o.UserId, (SELECT Txt FROM #ReturnReason WHERE i = 1 + FLOOR(o.r21 * @ReturnCnt)),
       N'Rejected', DATEADD(MINUTE, 1440 + CAST(5760 * o.r13 AS int), o.tDeliver),
       DATEADD(MINUTE, 1440 + CAST(5760 * o.r13 AS int) + 600 + CAST(2000 * o.r14 AS int), o.tDeliver),
       @SupportEmail, (SELECT Txt FROM #RejectNote WHERE i = 1 + FLOOR(o.r15 * @RejectCnt))
FROM #O o
CROSS APPLY (SELECT TOP 1 i.ItemId FROM #OI i WHERE i.Tmp = o.Tmp ORDER BY i.UnitPrice DESC) fi
WHERE o.Outcome IN ('Completed', 'Delivered') AND o.r22 < 0.015
  AND DATEADD(MINUTE, 1440 + 5760 + 600 + 2000, o.tDeliver) <= @Now;
INSERT #RR (Tmp, OrderId, ItemId, UserId, Reason, Status, RequestedAt, ResolvedAt, ResolvedBy, Notes)
SELECT o.Tmp, o.OrderId, fi.ItemId, o.UserId, (SELECT Txt FROM #ReturnReason WHERE i = 1 + FLOOR(o.r21 * @ReturnCnt)),
       N'Pending', DATEADD(MINUTE, CAST(DATEDIFF(MINUTE, o.tDeliver, @Now) * o.r13 AS int), o.tDeliver), NULL, NULL, NULL
FROM #O o
CROSS APPLY (SELECT TOP 1 i.ItemId FROM #OI i WHERE i.Tmp = o.Tmp ORDER BY i.UnitPrice DESC) fi
WHERE o.Outcome IN ('Completed', 'Delivered') AND o.r22 > 0.93
  AND o.tDeliver BETWEEN DATEADD(DAY, -6, @Now) AND DATEADD(HOUR, -6, @Now);

INSERT dbo.ReturnRequests (OrderId, OrderItemId, UserId, Reason, Status, RequestedAt, ResolvedAt, ResolvedBy, Notes)
SELECT OrderId, ItemId, UserId, Reason, Status, RequestedAt, ResolvedAt, ResolvedBy, Notes FROM #RR ORDER BY RequestedAt;
UPDATE r SET RrId = x.Id FROM #RR r JOIN dbo.ReturnRequests x ON x.OrderId = r.OrderId;
UPDATE o SET RrId = r.RrId FROM #O o JOIN #RR r ON r.Tmp = o.Tmp;

/* ---------------------------------------------------------------------
   11. Ví LaptopShop: nạp tiền, thanh toán, hoàn tiền (sổ cái có số dư trước/sau)
   --------------------------------------------------------------------- */
CREATE TABLE #WE (Id int IDENTITY PRIMARY KEY, UserN int, UserId int, At datetime, K int, Type int, Amount decimal(18,2),
                  RefType nvarchar(50), RefId nvarchar(50), Note nvarchar(500), CreatedBy nvarchar(50),
                  BalBefore decimal(18,2) NULL, BalAfter decimal(18,2) NULL);
-- Lần nạp đầu khi mở ví
INSERT #WE (UserN, UserId, At, K, Type, Amount, RefType, RefId, Note, CreatedBy)
SELECT u.n, u.UserId, f.At, 1, 1,
       CASE WHEN u.IsTest = 1 THEN 30000000 ELSE CASE CAST(r.r24 * 6 AS int) WHEN 0 THEN 2000000 WHEN 1 THEN 3000000 WHEN 2 THEN 5000000
                                                                            WHEN 3 THEN 10000000 WHEN 4 THEN 15000000 ELSE 20000000 END END,
       N'Manual', CAST(@AdminId AS nvarchar(20)),
       N'Nạp tiền qua chuyển khoản ' + (SELECT B FROM #Bank WHERE i = 1 + FLOOR(r.r22 * @BankCnt)), CAST(@AdminId AS nvarchar(20))
FROM #U u JOIN #UR r ON r.n = u.n
CROSS APPLY (SELECT At = DATEADD(MINUTE, CAST(r.r23 * CASE WHEN DATEDIFF(MINUTE, u.CreatedAt, @Now) > 43200 THEN 43200
                                                          ELSE DATEDIFF(MINUTE, u.CreatedAt, @Now) END AS int), u.CreatedAt)) f
WHERE u.HasWallet = 1;
-- Nạp thêm trước mỗi đơn trả bằng ví (làm tròn lên triệu)
INSERT #WE (UserN, UserId, At, K, Type, Amount, RefType, RefId, Note, CreatedBy)
SELECT o.UserN, o.UserId,
       CASE WHEN DATEADD(MINUTE, -(30 + CAST(2000 * o.r23 AS int)), o.OrderDate) < DATEADD(MINUTE, 5, u.CreatedAt)
            THEN DATEADD(MINUTE, 5, u.CreatedAt) ELSE DATEADD(MINUTE, -(30 + CAST(2000 * o.r23 AS int)), o.OrderDate) END,
       1, 1, CEILING(o.Total / 1000000) * 1000000, N'Manual', CAST(@AdminId AS nvarchar(20)),
       N'Nạp tiền qua chuyển khoản ' + (SELECT B FROM #Bank WHERE i = 1 + FLOOR(o.r22 * @BankCnt)), CAST(@AdminId AS nvarchar(20))
FROM #O o JOIN #U u ON u.n = o.UserN
WHERE o.PayMethod = N'wallet';
-- Thanh toán đơn (WalletService.PayAsync)
INSERT #WE (UserN, UserId, At, K, Type, Amount, RefType, RefId, Note, CreatedBy)
SELECT UserN, UserId, OrderDate, 2, 2, -Total, N'Order', CAST(OrderId AS nvarchar(20)),
       N'Thanh toán đơn hàng #' + CAST(OrderId AS nvarchar(20)), CAST(UserId AS nvarchar(20))
FROM #O WHERE PayMethod = N'wallet';
-- Hoàn tiền khi huỷ đơn đã trả bằng ví
INSERT #WE (UserN, UserId, At, K, Type, Amount, RefType, RefId, Note, CreatedBy)
SELECT UserN, UserId, tCancel, 3, 3, Total, N'Order', CAST(OrderId AS nvarchar(20)),
       N'Hoàn tiền đơn hàng #' + OrderNumber, N'System'
FROM #O WHERE PayMethod = N'wallet' AND Status = N'Cancelled';
-- Hoàn tiền khi yêu cầu đổi trả chuyển sang Refunded
INSERT #WE (UserN, UserId, At, K, Type, Amount, RefType, RefId, Note, CreatedBy)
SELECT o.UserN, o.UserId, o.tRefund, 3, 3, o.Total, N'Order', CAST(o.OrderId AS nvarchar(20)),
       N'Hoàn tiền yêu cầu #' + CAST(o.RrId AS nvarchar(20)) + N' — đơn #' + o.OrderNumber, N'System'
FROM #O o WHERE o.PayMethod = N'wallet' AND o.tRefund <= @Now AND o.RrId IS NOT NULL;

UPDATE w SET BalAfter = x.ba, BalBefore = x.ba - w.Amount
FROM #WE w JOIN (SELECT Id, ba = SUM(Amount) OVER (PARTITION BY UserN ORDER BY At, K, Id ROWS UNBOUNDED PRECEDING) FROM #WE) x ON x.Id = w.Id;
IF EXISTS (SELECT 1 FROM #WE WHERE BalAfter < 0)
    THROW 50010, N'Lỗi sinh dữ liệu: số dư ví âm.', 1;

INSERT dbo.UserWallets (UserId, Balance, LifetimeTopUp, LifetimeSpent, IsActive, IsLocked, CreatedAt, UpdatedAt)
SELECT UserId, SUM(Amount), SUM(CASE WHEN Type = 1 THEN Amount ELSE 0 END), SUM(CASE WHEN Type = 2 THEN -Amount ELSE 0 END),
       1, 0, MIN(At), MAX(At)
FROM #WE GROUP BY UserId;
INSERT dbo.WalletTransactions (WalletId, UserId, Type, Amount, BalanceBefore, BalanceAfter, ReferenceType, ReferenceId, Note, CreatedBy, CreatedAt)
SELECT w.Id, e.UserId, e.Type, e.Amount, e.BalBefore, e.BalAfter, e.RefType, e.RefId, e.Note, e.CreatedBy, e.At
FROM #WE e JOIN dbo.UserWallets w ON w.UserId = e.UserId ORDER BY e.At, e.K, e.Id;

/* ---------------------------------------------------------------------
   12. Điểm & hạng thành viên (cộng khi đơn Delivered, như LoyaltyService)
   --------------------------------------------------------------------- */
SELECT o.Tmp, o.Seq, o.UserN, o.UserId, o.OrderId, o.OrderNumber, o.Total, o.tDeliver,
       SpendBefore = ISNULL(SUM(o.Total) OVER (PARTITION BY o.UserN ORDER BY o.tDeliver, o.Seq
                                               ROWS BETWEEN UNBOUNDED PRECEDING AND 1 PRECEDING), 0),
       Rn = ROW_NUMBER() OVER (PARTITION BY o.UserN ORDER BY o.tDeliver, o.Seq),
       TierBefore = CAST(NULL AS int), Mult = CAST(NULL AS decimal(5,2)), Pts = CAST(NULL AS int),
       TierAfter = CAST(NULL AS int), CumPts = CAST(NULL AS int)
INTO #L FROM #O o WHERE o.tDeliver <= @Now AND o.Total > 0;

UPDATE l SET TierBefore = t.Id, Mult = t.PointsMultiplier
FROM #L l CROSS APPLY (SELECT TOP 1 Id, PointsMultiplier FROM #Tier WHERE MinSpend <= l.SpendBefore ORDER BY MinSpend DESC) t;
UPDATE #L SET Pts = CAST(FLOOR(Total / 1000 * Mult) AS int);
UPDATE l SET TierAfter = t.Id
FROM #L l CROSS APPLY (SELECT TOP 1 Id FROM #Tier WHERE MinSpend <= l.SpendBefore + l.Total ORDER BY MinSpend DESC) t;
UPDATE l SET CumPts = x.c
FROM #L l JOIN (SELECT Tmp, c = SUM(Pts) OVER (PARTITION BY UserN ORDER BY tDeliver, Seq ROWS UNBOUNDED PRECEDING) FROM #L) x ON x.Tmp = l.Tmp;

INSERT dbo.PointTransactions (UserId, OrderId, Points, Reason, CreatedAt)
SELECT UserId, OrderId, Pts, N'Hoàn thành đơn #' + OrderNumber + N' (+' + CAST(Pts AS nvarchar(10)) + N' điểm)', tDeliver
FROM #L ORDER BY tDeliver;

INSERT dbo.UserLoyalty (UserId, TierId, TotalPoints, LifetimeSpend, UpdatedAt)
SELECT l.UserId, l.TierAfter, l.CumPts, l.SpendBefore + l.Total, l.tDeliver
FROM #L l WHERE l.Rn = (SELECT MAX(Rn) FROM #L x WHERE x.UserN = l.UserN)
  AND NOT EXISTS (SELECT 1 FROM dbo.UserLoyalty ul WHERE ul.UserId = l.UserId);

/* ---------------------------------------------------------------------
   13. Thông báo (đơn hàng, điểm, lên hạng, mã WELCOME10)
   --------------------------------------------------------------------- */
CREATE TABLE #Nt (UserId int, Title nvarchar(150), Body nvarchar(1000), Type nvarchar(50), Url nvarchar(255), At datetime);
INSERT #Nt
SELECT o.UserId, N'Cập nhật đơn hàng #' + o.OrderNumber,
       CASE e.NewS
         WHEN N'Confirmed'  THEN N'Đơn hàng của bạn đã được xác nhận và đang chuẩn bị.'
         WHEN N'Processing' THEN N'Đơn hàng của bạn đang được xử lý.'
         WHEN N'Shipped'    THEN N'Đơn hàng của bạn đang được giao (mã vận đơn: ' + o.Tracking + N').'
         WHEN N'Delivered'  THEN N'Đơn hàng đã được giao thành công. Cảm ơn bạn đã mua sắm!'
         WHEN N'Completed'  THEN N'Đơn hàng đã hoàn thành. Cảm ơn bạn đã mua sắm tại LaptopShop!'
         WHEN N'Cancelled'  THEN N'Đơn hàng của bạn đã bị huỷ: ' + o.CancelReason
         WHEN N'Returned'   THEN N'Yêu cầu trả hàng của bạn đã được ghi nhận.'
         WHEN N'Refunded'   THEN N'Đơn hàng của bạn đã được hoàn tiền.' END,
       N'Order', N'/account/orders', e.At
FROM #Ev e JOIN #O o ON o.Tmp = e.Tmp;

INSERT #Nt
SELECT l.UserId, N'+' + CAST(l.Pts AS nvarchar(10)) + N' điểm thành viên',
       N'Bạn vừa nhận ' + CAST(l.Pts AS nvarchar(10)) + N' điểm từ đơn #' + l.OrderNumber + N' ('
       + FORMAT(l.Total, 'N0', 'vi-VN') + N'đ × hệ số ' + FORMAT(l.Mult, '0.0', 'vi-VN') + N'). Tổng điểm hiện tại: '
       + CAST(l.CumPts AS nvarchar(10)) + N'.',
       N'LoyaltyPoints', NULL, l.tDeliver
FROM #L l;

INSERT #Nt
SELECT l.UserId, N'🎉 Chúc mừng! Bạn đã lên hạng ' + tn.Name,
       N'Tổng chi tiêu của bạn đã đạt ' + FORMAT(l.SpendBefore + l.Total, 'N0', 'vi-VN') + N'đ — đủ điều kiện lên hạng ' + tn.Name
       + N' (từ hạng ' + tb.Name + N'). Từ bây giờ bạn được giảm ' + CAST(tn.DiscountPercent AS nvarchar(10))
       + N'% cho mọi đơn hàng và tích điểm với hệ số x' + FORMAT(tn.PointsMultiplier, '0.0', 'vi-VN') + N'.',
       N'LoyaltyTierUp', NULL, l.tDeliver
FROM #L l JOIN #Tier tn ON tn.Id = l.TierAfter JOIN #Tier tb ON tb.Id = l.TierBefore
WHERE l.TierAfter <> l.TierBefore;

IF EXISTS (SELECT 1 FROM #Coupon WHERE IsWelcome = 1)
    INSERT #Nt
    SELECT l.UserId, N'🎁 Bạn được tặng mã giảm giá WELCOME10',
           N'Cảm ơn bạn đã mua hàng! Dùng mã WELCOME10 ở đơn tiếp theo để được giảm 10% (tối đa 500k).',
           N'Coupon', NULL, l.tDeliver
    FROM #L l WHERE l.Rn = 1;

INSERT dbo.Notifications (UserId, Title, Body, Type, Url, IsRead, ReadAt, CreatedAt)
SELECT UserId, Title, Body, Type, Url,
       CASE WHEN At < DATEADD(DAY, -2, @Now) THEN 1 ELSE 0 END,
       CASE WHEN At < DATEADD(DAY, -2, @Now) THEN DATEADD(MINUTE, 5 + ABS(CHECKSUM(NEWID()) % 1440), At) END,
       At
FROM #Nt ORDER BY At;

/* ---------------------------------------------------------------------
   14. Phiếu bảo hành 24 tháng cho mọi sản phẩm đã giao
   --------------------------------------------------------------------- */
DECLARE @WrOffset int = ABS(CHECKSUM(NEWID()) % 900000);
INSERT dbo.WarrantyCertificates (WarrantyCode, OrderId, OrderItemId, ProductId, UserId, SerialNumber, ProductName, PurchaseDate,
                                 WarrantyMonths, StartDate, EndDate, Status, Notes, CreatedAt)
SELECT 'WR-' + CAST(YEAR(o.tDeliver) AS varchar(4)) + '-'
       + CAST(100000 + (ROW_NUMBER() OVER (ORDER BY o.tDeliver, i.ItemId) * 7919 + @WrOffset) % 900000 AS varchar(6)),
       o.OrderId, i.ItemId, i.ProductId, o.UserId, NULL, p.Name, o.OrderDate, 24,
       CAST(CAST(o.OrderDate AS date) AS datetime), DATEADD(MONTH, 24, CAST(CAST(o.OrderDate AS date) AS datetime)),
       CASE WHEN DATEADD(MINUTE, 30, o.tApprove) <= @Now THEN N'Voided' ELSE N'Active' END,
       CASE WHEN DATEADD(MINUTE, 30, o.tApprove) <= @Now THEN N'Vô hiệu do sản phẩm đã được trả lại' END,
       o.tDeliver
FROM #OI i JOIN #O o ON o.Tmp = i.Tmp JOIN #P p ON p.ProductId = i.ProductId
WHERE o.tDeliver <= @Now
ORDER BY o.tDeliver;

/* ---------------------------------------------------------------------
   15. Đánh giá sản phẩm (~38% người mua đã nhận hàng)
   --------------------------------------------------------------------- */
;WITH rv AS (
  SELECT o.UserId, i.ProductId, o.tDeliver, i.rCmt, i.rRevT,
         Rating = CASE WHEN o.tApprove <= @Now THEN CASE WHEN i.rRate < 0.5 THEN 1 ELSE 2 END
                       WHEN i.rRate < 0.55 THEN 5 WHEN i.rRate < 0.82 THEN 4 WHEN i.rRate < 0.92 THEN 3
                       WHEN i.rRate < 0.96 THEN 2 ELSE 1 END,
         rn = ROW_NUMBER() OVER (PARTITION BY o.UserId, i.ProductId ORDER BY o.tDeliver)
  FROM #OI i JOIN #O o ON o.Tmp = i.Tmp
  WHERE o.tDeliver <= DATEADD(DAY, -2, @Now)
    AND i.rRev < CASE WHEN o.tApprove <= @Now THEN 0.5 ELSE 0.38 END)
INSERT dbo.ProductReviews (ProductId, UserId, Rating, Comment, CreatedAt)
SELECT rv.ProductId, rv.UserId, rv.Rating,
       CASE WHEN rv.rCmt < 0.08 THEN NULL
            ELSE (SELECT Txt FROM #Cmt c WHERE c.Rating = rv.Rating
                  AND c.i = 1 + FLOOR((rv.rCmt - 0.08) / 0.92 * (SELECT COUNT(*) FROM #Cmt c2 WHERE c2.Rating = rv.Rating))) END,
       DATEADD(MINUTE, 2880 + CAST(rv.rRevT * CASE WHEN DATEDIFF(MINUTE, rv.tDeliver, @Now) - 2880 > 28800 THEN 28800
                                                   ELSE DATEDIFF(MINUTE, rv.tDeliver, @Now) - 2880 END AS int), rv.tDeliver)
FROM rv WHERE rv.rn = 1;

/* ---------------------------------------------------------------------
   16. Wishlist + giỏ hàng đang dở
   --------------------------------------------------------------------- */
INSERT dbo.Wishlists (UserId, ProductId, AddedAt)
SELECT u.UserId, p.ProductId,
       DATEADD(MINUTE, ABS(CHECKSUM(NEWID()) % (DATEDIFF(MINUTE, u.CreatedAt, @Now) + 1)), u.CreatedAt)
FROM #U u JOIN #UR r ON r.n = u.n
CROSS APPLY (SELECT TOP (CASE WHEN u.IsTest = 1 THEN 4 ELSE 1 + CAST(r.r19 * 5 AS int) END) ProductId FROM #P
             ORDER BY -LOG((ABS(CHECKSUM(NEWID(), u.n) % 1000000) + 0.5) / 1e6) / W) p
WHERE (u.IsTest = 1 OR r.r20 < 0.55)
  AND NOT EXISTS (SELECT 1 FROM dbo.Wishlists w WHERE w.UserId = u.UserId AND w.ProductId = p.ProductId);

CREATE TABLE #CU (UserId int PRIMARY KEY, K int, CreatedAt datetime,
                  rA float DEFAULT (ABS(CHECKSUM(NEWID()) % 1000000) / 1e6));
INSERT #CU (UserId, K, CreatedAt)
SELECT TOP 30 UserId, 1 + ABS(CHECKSUM(NEWID()) % 2), CreatedAt FROM #U
WHERE IsTest = 0 AND IsActive = 1 AND CreatedAt < DATEADD(DAY, -15, @Now) ORDER BY NEWID();
IF @TestUsable = 1
    INSERT #CU (UserId, K, CreatedAt) SELECT u.UserId, 2, u.CreatedAt FROM #U u
    WHERE u.n = 0 AND NOT EXISTS (SELECT 1 FROM dbo.ShoppingCarts sc WHERE sc.UserId = u.UserId);

CREATE TABLE #CI (UserId int, ProductId int, Price decimal(18,2), AddedAt datetime);
INSERT #CI
SELECT c.UserId, p.ProductId, p.Price, DATEADD(MINUTE, -CAST(60 + c.rA * 20000 AS int) - ABS(CHECKSUM(NEWID()) % 300), @Now)
FROM #CU c
CROSS APPLY (SELECT TOP (c.K) ProductId, Price FROM #P ORDER BY -LOG((ABS(CHECKSUM(NEWID(), c.UserId) % 1000000) + 0.5) / 1e6) / W) p;

INSERT dbo.ShoppingCarts (UserId, CreatedAt, UpdatedAt, TotalAmount)
SELECT UserId, MIN(AddedAt), MAX(AddedAt), SUM(Price) FROM #CI GROUP BY UserId;
INSERT dbo.ShoppingCartItems (ShoppingCartId, ProductId, Quantity, AddedAt, UnitPrice)
SELECT sc.Id, ci.ProductId, 1, ci.AddedAt, ci.Price
FROM #CI ci JOIN dbo.ShoppingCarts sc ON sc.UserId = ci.UserId;

/* ---------------------------------------------------------------------
   17. Kho: trừ khi đặt, hoàn khi huỷ, nhập bổ sung cuối tháng; đơn đang xử lý trừ thật
   --------------------------------------------------------------------- */
INSERT dbo.InventoryHistories (InventoryId, TransactionType, Quantity, UnitCost, TransactionDate, ReferenceId, ReferenceType, Notes, CreatedBy)
SELECT p.InvId, N'Sale', -i.Qty, 0, o.OrderDate, o.OrderId, N'Order', N'Đặt hàng #' + o.OrderNumber, N'System'
FROM #OI i JOIN #O o ON o.Tmp = i.Tmp JOIN #P p ON p.ProductId = i.ProductId
UNION ALL
SELECT p.InvId, N'Purchase', i.Qty, 0, o.tCancel, o.OrderId, N'Order', N'Hoàn kho — Admin hủy đơn #' + o.OrderNumber, N'System'
FROM #OI i JOIN #O o ON o.Tmp = i.Tmp JOIN #P p ON p.ProductId = i.ProductId
WHERE o.Status = N'Cancelled'
UNION ALL
SELECT x.InvId, N'Purchase', x.Q, x.AvgCost,
       CASE WHEN DATEADD(HOUR, 2, CAST(EOMONTH(x.M) AS datetime)) > @Now THEN DATEADD(HOUR, -1, @Now)
            ELSE DATEADD(HOUR, 2, CAST(EOMONTH(x.M) AS datetime)) END,
       NULL, NULL, N'Nhập hàng bổ sung từ nhà cung cấp', N'System'
FROM (SELECT p.InvId, p.AvgCost, M = DATEFROMPARTS(YEAR(DATEADD(HOUR, 7, o.OrderDate)), MONTH(DATEADD(HOUR, 7, o.OrderDate)), 1),
             Q = SUM(i.Qty)
      FROM #OI i JOIN #O o ON o.Tmp = i.Tmp JOIN #P p ON p.ProductId = i.ProductId
      WHERE o.Status IN (N'Delivered', N'Completed', N'Returned', N'Refunded')
      GROUP BY p.InvId, p.AvgCost, DATEFROMPARTS(YEAR(DATEADD(HOUR, 7, o.OrderDate)), MONTH(DATEADD(HOUR, 7, o.OrderDate)), 1)) x;

SELECT p.InvId, p.ProductId, p.Stock, p.AvgCost, Q = SUM(i.Qty), FirstAt = MIN(o.OrderDate)
INTO #Inflight
FROM #OI i JOIN #O o ON o.Tmp = i.Tmp JOIN #P p ON p.ProductId = i.ProductId
WHERE o.Status IN (N'Pending', N'Confirmed', N'Processing', N'Shipped')
GROUP BY p.InvId, p.ProductId, p.Stock, p.AvgCost;

INSERT dbo.InventoryHistories (InventoryId, TransactionType, Quantity, UnitCost, TransactionDate, Notes, CreatedBy)
SELECT InvId, N'Purchase', Q - Stock + 5, AvgCost, DATEADD(DAY, -1, FirstAt), N'Nhập hàng bổ sung từ nhà cung cấp', N'System'
FROM #Inflight WHERE Stock - Q < 1;

UPDATE inv SET CurrentStock = CASE WHEN f.Stock - f.Q < 1 THEN 5 ELSE f.Stock - f.Q END
FROM dbo.Inventories inv JOIN #Inflight f ON f.InvId = inv.Id;

UPDATE inv SET
  Status = CASE WHEN inv.CurrentStock <= 0 THEN 3 WHEN inv.CurrentStock <= inv.MinimumStock THEN 2 ELSE 1 END,
  LastUpdated = h.LastAt
FROM dbo.Inventories inv
JOIN (SELECT InventoryId, LastAt = MAX(TransactionDate) FROM dbo.InventoryHistories
      WHERE InventoryId IN (SELECT DISTINCT p.InvId FROM #OI i JOIN #P p ON p.ProductId = i.ProductId)
      GROUP BY InventoryId) h ON h.InventoryId = inv.Id;

UPDATE pr SET InStock = inv.CurrentStock
FROM dbo.Products pr JOIN dbo.Inventories inv ON inv.ProductId = pr.Id
WHERE pr.Id IN (SELECT ProductId FROM #OI);

/* ---------------------------------------------------------------------
   18. LastLoginAt không được sớm hơn lần đặt hàng / đánh giá cuối
   --------------------------------------------------------------------- */
UPDATE usr SET LastLoginAt = x.LastAct
FROM dbo.Users usr
JOIN (SELECT UserId, LastAct = MAX(At) FROM (
        SELECT UserId, At = DATEADD(MINUTE, 3, OrderDate) FROM #O
        UNION ALL SELECT UserId, CreatedAt FROM dbo.ProductReviews WHERE UserId IN (SELECT UserId FROM #U)
        UNION ALL SELECT UserId, AddedAt FROM #CI) a GROUP BY UserId) x ON x.UserId = usr.Id
WHERE usr.LastLoginAt IS NULL OR usr.LastLoginAt < x.LastAct;

COMMIT TRANSACTION;

/* ---------------------------------------------------------------------
   Tóm tắt
   --------------------------------------------------------------------- */
SELECT Users = (SELECT COUNT(*) FROM #U), Orders = (SELECT COUNT(*) FROM #O), Items = (SELECT COUNT(*) FROM #OI),
       RevenueDeliveredCompleted = (SELECT FORMAT(SUM(Total), 'N0', 'vi-VN') FROM #O WHERE Status IN (N'Delivered', N'Completed')),
       Reviews = (SELECT COUNT(*) FROM dbo.ProductReviews WHERE UserId IN (SELECT UserId FROM #U));
SELECT Status, Orders = COUNT(*) FROM #O GROUP BY Status ORDER BY COUNT(*) DESC;
