-- ============================================================
-- Migration 16: Showrooms
-- Quản lý thông tin showroom / chi nhánh hiển thị trang Liên hệ.
-- ============================================================

IF NOT EXISTS (
    SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Showrooms'
)
BEGIN
    CREATE TABLE Showrooms (
        Id           INT           NOT NULL IDENTITY(1,1),
        Name         NVARCHAR(150) NOT NULL,
        Address      NVARCHAR(300) NOT NULL,
        Phone        NVARCHAR(30)  NULL,
        Email        NVARCHAR(100) NULL,
        OpeningHours NVARCHAR(200) NULL,
        MapEmbedUrl  NVARCHAR(1000) NULL,   -- Google Maps embed URL
        IsActive     BIT           NOT NULL DEFAULT 1,
        DisplayOrder INT           NOT NULL DEFAULT 0,
        CreatedAt    DATETIME      NOT NULL DEFAULT GETDATE(),
        UpdatedAt    DATETIME      NULL,

        CONSTRAINT PK_Showrooms PRIMARY KEY (Id)
    );

    CREATE INDEX IX_Showrooms_IsActive ON Showrooms (IsActive);

    -- Seed dữ liệu mẫu
    INSERT INTO Showrooms (Name, Address, Phone, Email, OpeningHours, MapEmbedUrl, IsActive, DisplayOrder)
    VALUES
    (
        N'Chi nhánh Quận 1',
        N'123 Nguyễn Văn A, Phường Bến Nghé, Quận 1, TP. Hồ Chí Minh',
        '0798175906',
        'q1@laptopshop.vn',
        N'Thứ 2 – Chủ nhật: 8:00 – 22:00',
        NULL,   -- Cập nhật MapEmbedUrl từ admin sau
        1,
        0
    );

    PRINT 'Table Showrooms created + seeded.';
END
ELSE
    PRINT 'Table Showrooms already exists — skipping.';
GO
