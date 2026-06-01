-- =============================================
-- Migration: Bảng ProductGifts — quà tặng kèm theo sản phẩm.
-- Mỗi (ProductId, GiftProductId) duy nhất.
-- GiftPrice = 0 → tặng miễn phí; > 0 → ưu đãi giá kèm.
-- =============================================

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ProductGifts')
BEGIN
    CREATE TABLE [dbo].[ProductGifts]
    (
        [Id]            INT IDENTITY(1,1) NOT NULL,
        [ProductId]     INT NOT NULL,
        [GiftProductId] INT NOT NULL,
        [Quantity]      INT NOT NULL CONSTRAINT [DF_ProductGifts_Quantity] DEFAULT (1),
        [GiftPrice]     DECIMAL(18,2) NOT NULL CONSTRAINT [DF_ProductGifts_GiftPrice] DEFAULT (0),
        [Note]          NVARCHAR(255) NULL,
        [IsActive]      BIT NOT NULL CONSTRAINT [DF_ProductGifts_IsActive] DEFAULT (1),
        [CreatedAt]     DATETIME NOT NULL CONSTRAINT [DF_ProductGifts_CreatedAt] DEFAULT (GETUTCDATE()),
        [CreatedBy]     NVARCHAR(50) NULL,

        CONSTRAINT [PK_ProductGifts] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_ProductGifts_Product]
            FOREIGN KEY ([ProductId])     REFERENCES [dbo].[Products]([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_ProductGifts_GiftProduct]
            FOREIGN KEY ([GiftProductId]) REFERENCES [dbo].[Products]([Id])
            -- NO ACTION để tránh multiple cascade paths
    );

    CREATE UNIQUE INDEX [UX_ProductGifts_Product_Gift]
        ON [dbo].[ProductGifts]([ProductId], [GiftProductId]);

    PRINT 'Đã tạo bảng ProductGifts.';
END
ELSE
    PRINT 'Bảng ProductGifts đã tồn tại — bỏ qua.';
GO
