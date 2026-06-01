-- =============================================
-- Migration: Bảng WalletRedeemCodes — mã quà tặng nạp ví.
-- Admin generate (POST /wallet/codes/generate)
-- User redeem (POST /wallet/codes/redeem) → cộng tiền vào ví + tạo WalletTransaction.
-- =============================================

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'WalletRedeemCodes')
BEGIN
    CREATE TABLE [dbo].[WalletRedeemCodes]
    (
        [Id]           INT IDENTITY(1,1) NOT NULL,
        [Code]         NVARCHAR(40) NOT NULL,
        [Amount]       DECIMAL(18,2) NOT NULL,
        [Note]         NVARCHAR(200) NULL,
        [CreatedAt]    DATETIME NOT NULL CONSTRAINT [DF_WalletRedeemCodes_CreatedAt] DEFAULT (GETUTCDATE()),
        [CreatedBy]    NVARCHAR(50) NULL,
        [ExpiresAt]    DATETIME NULL,
        [UsedByUserId] INT NULL,
        [UsedAt]       DATETIME NULL,

        CONSTRAINT [PK_WalletRedeemCodes] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_WalletRedeemCodes_Users]
            FOREIGN KEY ([UsedByUserId]) REFERENCES [dbo].[Users]([Id]) ON DELETE SET NULL
    );

    CREATE UNIQUE INDEX [UX_WalletRedeemCodes_Code] ON [dbo].[WalletRedeemCodes]([Code]);

    PRINT 'Đã tạo bảng WalletRedeemCodes.';
END
ELSE
BEGIN
    PRINT 'Bảng WalletRedeemCodes đã tồn tại — bỏ qua.';
END
GO
