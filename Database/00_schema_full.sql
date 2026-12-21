CREATE TABLE [Banners] (
    [Id] int NOT NULL IDENTITY,
    [Title] nvarchar(150) NOT NULL,
    [Subtitle] nvarchar(255) NULL,
    [ImageUrl] nvarchar(500) NOT NULL,
    [LinkUrl] nvarchar(500) NULL,
    [Position] nvarchar(50) NOT NULL DEFAULT N'HOMEPAGE_TOP',
    [DisplayOrder] int NOT NULL,
    [StartsAt] datetime2 NULL,
    [EndsAt] datetime2 NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [StyleConfig] nvarchar(max) NULL,
    CONSTRAINT [PK_Banners] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Brands] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(100) NOT NULL,
    [Description] nvarchar(max) NULL,
    [Slug] varchar(200) NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [CreatedAt] datetime NOT NULL DEFAULT (GETUTCDATE()),
    CONSTRAINT [PK__Brands__3214EC07] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [ContactMessages] (
    [Id] int NOT NULL IDENTITY,
    [FullName] nvarchar(100) NOT NULL,
    [Email] nvarchar(100) NOT NULL,
    [Phone] nvarchar(20) NULL,
    [Subject] nvarchar(200) NULL,
    [Message] nvarchar(max) NOT NULL,
    [IsHandled] bit NOT NULL,
    [HandledBy] nvarchar(100) NULL,
    [HandledAt] datetime2 NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_ContactMessages] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Coupons] (
    [Id] int NOT NULL IDENTITY,
    [Code] nvarchar(50) NOT NULL,
    [Description] nvarchar(255) NULL,
    [DiscountType] nvarchar(20) NOT NULL DEFAULT N'PERCENT',
    [DiscountValue] decimal(18,2) NOT NULL,
    [MinOrderAmount] decimal(18,2) NOT NULL,
    [MaxDiscountAmount] decimal(18,2) NULL,
    [UsageLimit] int NULL,
    [UsageLimitPerUser] int NULL,
    [UsedCount] int NOT NULL,
    [StartsAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [EndsAt] datetime2 NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [CreatedBy] nvarchar(100) NULL,
    CONSTRAINT [PK_Coupons] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Gifts] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(max) NOT NULL,
    [Description] nvarchar(max) NULL,
    [ThumbnailUrl] nvarchar(max) NULL,
    [Stock] int NOT NULL,
    [TotalDistributed] int NOT NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    [CreatedBy] nvarchar(max) NULL,
    CONSTRAINT [PK_Gifts] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [LoyaltyTiers] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(50) NOT NULL,
    [MinSpend] decimal(18,2) NOT NULL,
    [DiscountPercent] decimal(5,2) NOT NULL,
    [PointsMultiplier] decimal(5,2) NOT NULL DEFAULT 1.0,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    CONSTRAINT [PK_LoyaltyTiers] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [ProductAttributes] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(50) NOT NULL,
    [Slug] varchar(80) NOT NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [DataType] varchar(20) NOT NULL DEFAULT 'Option',
    [Unit] nvarchar(20) NULL,
    [Description] nvarchar(300) NULL,
    [MinValue] decimal(18,4) NULL,
    [MaxValue] decimal(18,4) NULL,
    CONSTRAINT [PK_ProductAttributes] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_ProductAttributes_DataType] CHECK ([DataType] IN ('Text','Number','Boolean','Option','MultiOption'))
);
GO


CREATE TABLE [ProductGroups] (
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
);
GO


CREATE TABLE [ProductTags] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(80) NOT NULL,
    [Slug] varchar(120) NOT NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    CONSTRAINT [PK_ProductTags] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Roles] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(100) NOT NULL,
    [Code] nvarchar(50) NOT NULL DEFAULT N'',
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    CONSTRAINT [PK__Roles__3214EC07A09B5C70] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Showrooms] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(150) NOT NULL,
    [Address] nvarchar(300) NOT NULL,
    [Phone] nvarchar(30) NULL,
    [Email] nvarchar(100) NULL,
    [OpeningHours] nvarchar(200) NULL,
    [MapEmbedUrl] nvarchar(1000) NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [DisplayOrder] int NOT NULL DEFAULT 0,
    [Status] nvarchar(30) NOT NULL DEFAULT N'Open',
    [CreatedAt] datetime NOT NULL DEFAULT ((getdate())),
    [UpdatedAt] datetime NULL,
    CONSTRAINT [PK_Showrooms] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Suppliers] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(200) NOT NULL,
    [ContactName] nvarchar(100) NULL,
    [Email] nvarchar(100) NULL,
    [Phone] nvarchar(20) NULL,
    [Address] nvarchar(500) NULL,
    [Website] nvarchar(255) NULL,
    [Notes] nvarchar(1000) NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [CreatedAt] datetime NOT NULL DEFAULT ((getdate())),
    [UpdatedAt] datetime NULL,
    CONSTRAINT [PK__Suppliers__3214EC07] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [SysFile] (
    [Id] int NOT NULL IDENTITY,
    [FileName] nvarchar(255) NOT NULL,
    [FilePath] nvarchar(255) NOT NULL,
    [FileUrl] nvarchar(255) NOT NULL,
    [FileType] nvarchar(50) NOT NULL,
    [FileSize] bigint NOT NULL,
    [StorageType] nvarchar(100) NOT NULL DEFAULT N'local',
    [UploadedAt] datetime NOT NULL DEFAULT ((getdate())),
    [UploadedBy] nvarchar(50) NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    CONSTRAINT [PK__SysFiles__3214EC07] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [ProductAttributeValues] (
    [Id] int NOT NULL IDENTITY,
    [AttributeId] int NOT NULL,
    [Value] nvarchar(100) NOT NULL,
    [DisplayOrder] int NOT NULL DEFAULT 0,
    [Slug] varchar(120) NULL,
    CONSTRAINT [PK_ProductAttributeValues] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PAV_Attributes] FOREIGN KEY ([AttributeId]) REFERENCES [ProductAttributes] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [Categories] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(100) NOT NULL,
    [Slug] varchar(200) NOT NULL,
    [Description] nvarchar(255) NULL,
    [ParentId] int NULL,
    [GroupId] int NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [DisplayOrder] int NOT NULL DEFAULT 0,
    [ImageFileId] bigint NULL,
    [MetaTitle] nvarchar(150) NULL,
    [MetaDescription] nvarchar(300) NULL,
    [MetaKeywords] nvarchar(200) NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    [UpdatedAt] datetime2 NULL,
    [CreatedBy] nvarchar(64) NULL,
    [UpdatedBy] nvarchar(64) NULL,
    [IsDeleted] bit NOT NULL,
    [DeletedAt] datetime2 NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_Categories] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Categories_Categories_ParentId] FOREIGN KEY ([ParentId]) REFERENCES [Categories] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Categories_ProductGroups] FOREIGN KEY ([GroupId]) REFERENCES [ProductGroups] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [RolePermissions] (
    [RoleId] int NOT NULL,
    [Permission] varchar(100) NOT NULL,
    [GrantedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [GrantedByUserId] int NULL,
    CONSTRAINT [PK_RolePermissions] PRIMARY KEY ([RoleId], [Permission]),
    CONSTRAINT [FK_RolePermissions_Roles] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [Users] (
    [Id] int NOT NULL IDENTITY,
    [FirstName] nvarchar(50) NOT NULL,
    [LastName] nvarchar(50) NOT NULL,
    [Email] nvarchar(100) NOT NULL,
    [PasswordHash] nvarchar(255) NULL,
    [Phone] nvarchar(20) NULL,
    [AvatarUrl] nvarchar(255) NULL,
    [Token] nvarchar(255) NULL,
    [RefreshToken] nvarchar(512) NULL,
    [RefreshTokenExpiryTime] datetime2 NULL,
    [LastLoginAt] datetime2 NULL,
    [LoginAttempts] int NOT NULL DEFAULT 0,
    [IsLocked] bit NOT NULL DEFAULT CAST(0 AS bit),
    [LockedUntil] datetime2 NULL,
    [RoleId] int NOT NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [EmailConfirmed] bit NOT NULL DEFAULT CAST(0 AS bit),
    [VerificationToken] nvarchar(100) NULL,
    [VerificationTokenExpiry] datetime2 NULL,
    [Gender] nvarchar(50) NULL,
    [DateOfBirth] datetime2 NULL,
    [CreatedAt] datetime NOT NULL DEFAULT ((getdate())),
    [UpdatedAt] datetime2 NULL,
    [CreatedBy] nvarchar(100) NULL,
    [UpdatedBy] nvarchar(100) NULL,
    CONSTRAINT [PK__Users__3214EC07F0A62389] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Users_Roles] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id])
);
GO


CREATE TABLE [SupplierOrders] (
    [Id] int NOT NULL IDENTITY,
    [PurchaseNumber] nvarchar(50) NOT NULL,
    [SupplierId] int NOT NULL,
    [OrderDate] datetime NOT NULL DEFAULT ((getdate())),
    [Status] nvarchar(50) NOT NULL DEFAULT N'Pending',
    [TotalAmount] decimal(18,2) NOT NULL DEFAULT 0.0,
    [DeliveryDate] datetime NULL,
    [Notes] nvarchar(1000) NULL,
    [CreatedAt] datetime NOT NULL DEFAULT ((getdate())),
    [UpdatedAt] datetime NULL,
    [CreatedBy] nvarchar(100) NULL,
    CONSTRAINT [PK__SupplierOrders__3214EC07] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SupplierOrders_Suppliers] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [CategoryAttributes] (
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
    CONSTRAINT [FK_CategoryAttributes_Categories] FOREIGN KEY ([CategoryId]) REFERENCES [Categories] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_CategoryAttributes_ProductAttributes] FOREIGN KEY ([AttributeId]) REFERENCES [ProductAttributes] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_CategoryAttributes_ProductGroups] FOREIGN KEY ([GroupId]) REFERENCES [ProductGroups] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [Products] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(150) NOT NULL,
    [Slug] varchar(200) NOT NULL,
    [Description] nvarchar(max) NULL,
    [Price] decimal(18,2) NOT NULL,
    [Discount] decimal(5,2) NULL DEFAULT 0.0,
    [InStock] int NULL DEFAULT 0,
    [CategoryId] int NULL,
    [BrandId] int NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [IsFeatured] bit NOT NULL DEFAULT CAST(0 AS bit),
    [CreatedAt] datetime NULL DEFAULT (GETUTCDATE()),
    [UpdatedAt] datetime NULL,
    CONSTRAINT [PK__Products__3214EC078E5484EF] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Products_Brands_BrandId] FOREIGN KEY ([BrandId]) REFERENCES [Brands] ([Id]),
    CONSTRAINT [FK__Products__Catego__4316F928] FOREIGN KEY ([CategoryId]) REFERENCES [Categories] ([Id])
);
GO


CREATE TABLE [ActivityLogs] (
    [Id] bigint NOT NULL IDENTITY,
    [UserId] int NULL,
    [SessionId] nvarchar(64) NULL,
    [EventType] nvarchar(50) NOT NULL,
    [Metadata] nvarchar(max) NULL,
    [IpAddress] nvarchar(45) NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_ActivityLogs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ActivityLogs_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE SET NULL
);
GO


CREATE TABLE [AuditLogs] (
    [Id] bigint NOT NULL IDENTITY,
    [UserId] int NULL,
    [EntityName] nvarchar(100) NOT NULL,
    [EntityId] nvarchar(50) NULL,
    [Action] nvarchar(20) NOT NULL,
    [OldValues] nvarchar(max) NULL,
    [NewValues] nvarchar(max) NULL,
    [IpAddress] nvarchar(45) NULL,
    [UserAgent] nvarchar(255) NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AuditLogs_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE SET NULL
);
GO


CREATE TABLE [Notifications] (
    [Id] bigint NOT NULL IDENTITY,
    [UserId] int NULL,
    [Title] nvarchar(150) NOT NULL,
    [Body] nvarchar(1000) NULL,
    [Type] nvarchar(50) NOT NULL DEFAULT N'INFO',
    [Url] nvarchar(255) NULL,
    [IsRead] bit NOT NULL DEFAULT CAST(0 AS bit),
    [ReadAt] datetime2 NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Notifications_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [Posts] (
    [Id] int NOT NULL IDENTITY,
    [AuthorUserId] int NULL,
    [Title] nvarchar(200) NOT NULL,
    [Slug] varchar(220) NOT NULL,
    [Excerpt] nvarchar(500) NULL,
    [Content] nvarchar(max) NULL,
    [CoverImageUrl] nvarchar(500) NULL,
    [Category] nvarchar(50) NULL,
    [IsFeatured] bit NOT NULL DEFAULT CAST(0 AS bit),
    [Status] nvarchar(20) NOT NULL DEFAULT N'DRAFT',
    [PublishedAt] datetime2 NULL,
    [ViewCount] int NOT NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_Posts] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Posts_Users_AuthorUserId] FOREIGN KEY ([AuthorUserId]) REFERENCES [Users] ([Id]) ON DELETE SET NULL
);
GO


CREATE TABLE [ShoppingCarts] (
    [Id] int NOT NULL IDENTITY,
    [UserId] int NOT NULL,
    [CreatedAt] datetime NOT NULL DEFAULT ((getdate())),
    [UpdatedAt] datetime NOT NULL DEFAULT ((getdate())),
    [TotalAmount] decimal(18,2) NOT NULL DEFAULT 0.0,
    CONSTRAINT [PK__ShoppingCarts__3214EC07] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ShoppingCarts_Users] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [StocktakeSessions] (
    [Id] int NOT NULL IDENTITY,
    [Code] varchar(30) NOT NULL,
    [Title] nvarchar(200) NOT NULL,
    [Status] varchar(20) NOT NULL DEFAULT 'Counting',
    [Scope] nvarchar(300) NULL,
    [Notes] nvarchar(1000) NULL,
    [ReviewNote] nvarchar(1000) NULL,
    [CreatedByUserId] int NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [SubmittedByUserId] int NULL,
    [SubmittedAt] datetime2 NULL,
    [ReviewedByUserId] int NULL,
    [ReviewedAt] datetime2 NULL,
    CONSTRAINT [PK_StocktakeSessions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_StocktakeSessions_CreatedBy] FOREIGN KEY ([CreatedByUserId]) REFERENCES [Users] ([Id]),
    CONSTRAINT [FK_StocktakeSessions_ReviewedBy] FOREIGN KEY ([ReviewedByUserId]) REFERENCES [Users] ([Id]),
    CONSTRAINT [FK_StocktakeSessions_SubmittedBy] FOREIGN KEY ([SubmittedByUserId]) REFERENCES [Users] ([Id])
);
GO


CREATE TABLE [UserAddresses] (
    [Id] int NOT NULL IDENTITY,
    [UserId] int NULL,
    [FullName] nvarchar(100) NULL,
    [Phone] nvarchar(20) NULL,
    [AddressLine] nvarchar(255) NULL,
    [City] nvarchar(100) NULL,
    [District] nvarchar(100) NULL,
    [Ward] nvarchar(100) NULL,
    [IsDefault] bit NOT NULL DEFAULT CAST(0 AS bit),
    [CountryCode] nvarchar(5) NOT NULL DEFAULT N'VN',
    [PostalCode] nvarchar(20) NULL,
    [CreatedAt] datetime NOT NULL DEFAULT ((getutcdate())),
    [DeletedAt] datetimeoffset NULL,
    [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
    [UpdatedAt] datetimeoffset NULL,
    CONSTRAINT [PK__UserAddr__3214EC07499E7131] PRIMARY KEY ([Id]),
    CONSTRAINT [FK__UserAddre__UserI__5BE2A6F2] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id])
);
GO


CREATE TABLE [UserLoyalty] (
    [UserId] int NOT NULL,
    [TierId] int NOT NULL,
    [TotalPoints] int NOT NULL,
    [LifetimeSpend] decimal(18,2) NOT NULL,
    [UpdatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_UserLoyalty] PRIMARY KEY ([UserId]),
    CONSTRAINT [FK_UserLoyalty_Tier] FOREIGN KEY ([TierId]) REFERENCES [LoyaltyTiers] ([Id]),
    CONSTRAINT [FK_UserLoyalty_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [UserWallets] (
    [Id] int NOT NULL IDENTITY,
    [UserId] int NOT NULL,
    [Balance] decimal(18,2) NOT NULL DEFAULT 0.0,
    [LifetimeTopUp] decimal(18,2) NOT NULL DEFAULT 0.0,
    [LifetimeSpent] decimal(18,2) NOT NULL DEFAULT 0.0,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [IsLocked] bit NOT NULL DEFAULT CAST(0 AS bit),
    [LockReason] nvarchar(255) NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    [UpdatedAt] datetime2 NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_UserWallets] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_UserWallets_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [WalletRedeemCodes] (
    [Id] int NOT NULL IDENTITY,
    [Code] nvarchar(40) NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [Note] nvarchar(200) NULL,
    [CreatedAt] datetime NOT NULL DEFAULT ((getutcdate())),
    [CreatedBy] nvarchar(50) NULL,
    [ExpiresAt] datetime NULL,
    [UsedByUserId] int NULL,
    [UsedAt] datetime NULL,
    CONSTRAINT [PK_WalletRedeemCodes] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_WalletRedeemCodes_Users_UsedByUserId] FOREIGN KEY ([UsedByUserId]) REFERENCES [Users] ([Id]) ON DELETE SET NULL
);
GO


CREATE TABLE [ProductComments] (
    [Id] int NOT NULL IDENTITY,
    [ProductId] int NOT NULL,
    [UserId] int NOT NULL,
    [Content] nvarchar(2000) NOT NULL,
    [ParentCommentId] int NULL,
    [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
    [CreatedAt] datetime NOT NULL DEFAULT ((getdate())),
    [UpdatedAt] datetime NULL,
    CONSTRAINT [PK_ProductComments] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ProductComments_ProductComments_ParentCommentId] FOREIGN KEY ([ParentCommentId]) REFERENCES [ProductComments] ([Id]),
    CONSTRAINT [FK_ProductComments_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_ProductComments_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [ProductGifts] (
    [Id] int NOT NULL IDENTITY,
    [ProductId] int NOT NULL,
    [GiftProductId] int NULL,
    [GiftId] int NULL,
    [Quantity] int NOT NULL DEFAULT 1,
    [GiftPrice] decimal(18,2) NOT NULL DEFAULT 0.0,
    [Note] nvarchar(255) NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [DistributedCount] int NOT NULL,
    [CreatedAt] datetime NOT NULL DEFAULT ((getutcdate())),
    [CreatedBy] nvarchar(50) NULL,
    CONSTRAINT [PK_ProductGifts] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ProductGifts_Gifts_GiftId] FOREIGN KEY ([GiftId]) REFERENCES [Gifts] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ProductGifts_Products_GiftProductId] FOREIGN KEY ([GiftProductId]) REFERENCES [Products] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ProductGifts_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [ProductImages] (
    [Id] int NOT NULL IDENTITY,
    [ProductId] int NOT NULL,
    [SysFileId] int NULL,
    [ImageUrl] nvarchar(255) NOT NULL,
    [IsMain] bit NOT NULL DEFAULT CAST(0 AS bit),
    [FileType] nvarchar(50) NOT NULL,
    [FileSize] bigint NOT NULL DEFAULT CAST(0 AS bigint),
    [DisplayOrder] int NOT NULL DEFAULT 0,
    [AltText] nvarchar(255) NULL,
    [Title] nvarchar(100) NULL,
    [CreatedAt] datetime NOT NULL DEFAULT (GETDATE()),
    [UploadedAt] datetime NOT NULL DEFAULT (GETDATE()),
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [CreatedBy] nvarchar(50) NULL,
    CONSTRAINT [PK__ProductI__3214EC078C5F1344] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ProductImages_Products] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_ProductImages_SysFiles] FOREIGN KEY ([SysFileId]) REFERENCES [SysFile] ([Id]) ON DELETE SET NULL
);
GO


CREATE TABLE [ProductReviews] (
    [Id] int NOT NULL IDENTITY,
    [ProductId] int NULL,
    [UserId] int NULL,
    [Rating] int NULL,
    [Comment] nvarchar(2000) NULL,
    [CreatedAt] datetime NULL DEFAULT ((getdate())),
    CONSTRAINT [PK_ProductReviews] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ProductReviews_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_ProductReviews_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE SET NULL
);
GO


CREATE TABLE [ProductSpecifications] (
    [Id] int NOT NULL IDENTITY,
    [ProductId] int NULL,
    [CPU] nvarchar(200) NULL,
    [RAM] nvarchar(100) NULL,
    [Storage] nvarchar(200) NULL,
    [GPU] nvarchar(200) NULL,
    [Screen] nvarchar(200) NULL,
    [OS] nvarchar(100) NULL,
    [Ports] nvarchar(500) NULL,
    [Weight] nvarchar(50) NULL,
    [Battery] nvarchar(100) NULL,
    CONSTRAINT [PK__ProductS__3214EC077A3B327A] PRIMARY KEY ([Id]),
    CONSTRAINT [FK__ProductSp__Produ__49C3F6B7] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id])
);
GO


CREATE TABLE [ProductSpecValues] (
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
    CONSTRAINT [FK_ProductSpecValues_ProductAttributeValues] FOREIGN KEY ([AttributeValueId]) REFERENCES [ProductAttributeValues] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ProductSpecValues_ProductAttributes] FOREIGN KEY ([AttributeId]) REFERENCES [ProductAttributes] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ProductSpecValues_Products] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [ProductTagMap] (
    [ProductId] int NOT NULL,
    [TagId] int NOT NULL,
    CONSTRAINT [PK_ProductTagMap] PRIMARY KEY ([ProductId], [TagId]),
    CONSTRAINT [FK_ProductTagMap_Products] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_ProductTagMap_Tags] FOREIGN KEY ([TagId]) REFERENCES [ProductTags] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [SupplierOrderItems] (
    [Id] int NOT NULL IDENTITY,
    [SupplierOrderId] int NOT NULL,
    [ProductId] int NOT NULL,
    [Quantity] int NOT NULL,
    [UnitCost] decimal(18,2) NOT NULL,
    [TotalCost] decimal(18,2) NOT NULL,
    [ReceivedQuantity] int NOT NULL DEFAULT 0,
    [Notes] nvarchar(500) NULL,
    CONSTRAINT [PK__SupplierOrderItems__3214EC07] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SupplierOrderItems_Products] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_SupplierOrderItems_SupplierOrders] FOREIGN KEY ([SupplierOrderId]) REFERENCES [SupplierOrders] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [Wishlists] (
    [Id] int NOT NULL IDENTITY,
    [UserId] int NOT NULL,
    [ProductId] int NOT NULL,
    [AddedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_Wishlists] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Wishlists_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Wishlists_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [Orders] (
    [Id] int NOT NULL IDENTITY,
    [OrderNumber] nvarchar(50) NOT NULL,
    [UserId] int NULL,
    [ShippingAddressId] int NULL,
    [OrderDate] datetime NOT NULL DEFAULT ((getdate())),
    [Status] nvarchar(50) NOT NULL DEFAULT N'Pending',
    [SubTotal] decimal(18,2) NOT NULL DEFAULT 0.0,
    [DiscountAmount] decimal(18,2) NOT NULL DEFAULT 0.0,
    [DiscountCode] nvarchar(100) NULL,
    [TaxAmount] decimal(18,2) NOT NULL DEFAULT 0.0,
    [ShippingFee] decimal(18,2) NOT NULL DEFAULT 0.0,
    [TotalAmount] decimal(18,2) NOT NULL,
    [ShippingMethod] nvarchar(50) NULL,
    [PaymentMethod] nvarchar(50) NULL,
    [IsPaid] bit NOT NULL DEFAULT CAST(0 AS bit),
    [PaidDate] datetime NULL,
    [Notes] nvarchar(1000) NULL,
    [IdempotencyKey] varchar(64) NULL,
    [TrackingNumber] nvarchar(max) NULL,
    [CancelReason] nvarchar(max) NULL,
    [EstimatedDelivery] datetime2 NULL,
    [CreatedAt] datetime NOT NULL DEFAULT ((getdate())),
    [UpdatedAt] datetime NULL,
    [CreatedBy] nvarchar(100) NULL,
    [UpdatedBy] nvarchar(100) NULL,
    CONSTRAINT [PK__Orders__3214EC07B7B3B259] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Orders_UserAddresses_ShippingAddressId] FOREIGN KEY ([ShippingAddressId]) REFERENCES [UserAddresses] ([Id]) ON DELETE SET NULL,
    CONSTRAINT [FK__Orders__UserId__4E88ABD4] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id])
);
GO


CREATE TABLE [WalletTransactions] (
    [Id] bigint NOT NULL IDENTITY,
    [WalletId] int NOT NULL,
    [UserId] int NOT NULL,
    [Type] int NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [BalanceBefore] decimal(18,2) NOT NULL,
    [BalanceAfter] decimal(18,2) NOT NULL,
    [ReferenceType] nvarchar(50) NULL,
    [ReferenceId] nvarchar(50) NULL,
    [Note] nvarchar(500) NULL,
    [CreatedBy] nvarchar(50) NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_WalletTransactions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_WalletTransactions_UserWallets_WalletId] FOREIGN KEY ([WalletId]) REFERENCES [UserWallets] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_WalletTransactions_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [ProductVariants] (
    [Id] int NOT NULL IDENTITY,
    [ProductId] int NOT NULL,
    [SKU] nvarchar(100) NOT NULL,
    [Price] decimal(18,2) NOT NULL,
    [CompareAtPrice] decimal(18,2) NULL,
    [CostPrice] decimal(18,2) NULL,
    [StockQuantity] int NOT NULL,
    [Barcode] nvarchar(80) NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [Name] nvarchar(200) NULL,
    [ImageId] int NULL,
    [IsDefault] bit NOT NULL DEFAULT CAST(0 AS bit),
    [DisplayOrder] int NOT NULL DEFAULT 0,
    [UpdatedAt] datetime2 NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_ProductVariants] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_ProductVariants_CompareAtPrice] CHECK ([CompareAtPrice] IS NULL OR [CompareAtPrice] >= [Price]),
    CONSTRAINT [CK_ProductVariants_Price] CHECK ([Price] >= 0),
    CONSTRAINT [FK_ProductVariants_ProductImages] FOREIGN KEY ([ImageId]) REFERENCES [ProductImages] ([Id]),
    CONSTRAINT [FK_ProductVariants_Products] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [CouponUsages] (
    [Id] bigint NOT NULL IDENTITY,
    [CouponId] int NOT NULL,
    [UserId] int NULL,
    [OrderId] int NULL,
    [AmountSaved] decimal(18,2) NOT NULL,
    [UsedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_CouponUsages] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_CouponUsages_Coupons] FOREIGN KEY ([CouponId]) REFERENCES [Coupons] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_CouponUsages_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE SET NULL,
    CONSTRAINT [FK_CouponUsages_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE SET NULL
);
GO


CREATE TABLE [GiftDistributions] (
    [Id] int NOT NULL IDENTITY,
    [GiftId] int NOT NULL,
    [OrderId] int NULL,
    [Quantity] int NOT NULL,
    [DistributedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_GiftDistributions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_GiftDistributions_Gifts_GiftId] FOREIGN KEY ([GiftId]) REFERENCES [Gifts] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_GiftDistributions_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id])
);
GO


CREATE TABLE [OrderHistories] (
    [Id] int NOT NULL IDENTITY,
    [OrderId] int NOT NULL,
    [OldStatus] nvarchar(50) NOT NULL,
    [NewStatus] nvarchar(50) NOT NULL,
    [ChangedAt] datetime NOT NULL DEFAULT ((getdate())),
    [ChangedBy] nvarchar(100) NULL,
    [Notes] nvarchar(500) NULL,
    CONSTRAINT [PK__OrderHistories__3214EC07] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_OrderHistories_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [PaymentTransactions] (
    [Id] int NOT NULL IDENTITY,
    [OrderId] int NULL,
    [PaymentMethod] nvarchar(50) NULL,
    [Status] nvarchar(50) NULL,
    [TransactionDate] datetime NULL DEFAULT ((getdate())),
    CONSTRAINT [PK__PaymentT__3214EC072905DF2C] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PaymentTransactions_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id])
);
GO


CREATE TABLE [PointTransactions] (
    [Id] bigint NOT NULL IDENTITY,
    [UserId] int NOT NULL,
    [OrderId] int NULL,
    [Points] int NOT NULL,
    [Reason] nvarchar(100) NOT NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_PointTransactions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PointTransactions_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE SET NULL,
    CONSTRAINT [FK_PointTransactions_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [Inventories] (
    [Id] int NOT NULL IDENTITY,
    [ProductId] int NOT NULL,
    [VariantId] int NULL,
    [CurrentStock] int NOT NULL DEFAULT 0,
    [MinimumStock] int NOT NULL DEFAULT 5,
    [ReorderPoint] int NOT NULL DEFAULT 10,
    [AverageCost] decimal(18,2) NOT NULL DEFAULT 0.0,
    [LastPurchasePrice] decimal(18,2) NOT NULL DEFAULT 0.0,
    [LastUpdated] datetime NOT NULL DEFAULT ((getdate())),
    [Location] nvarchar(100) NULL,
    [Status] int NOT NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK__Inventories__3214EC07] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Inventories_CurrentStock_NonNegative] CHECK ([CurrentStock] >= 0),
    CONSTRAINT [FK_Inventories_ProductVariants] FOREIGN KEY ([VariantId]) REFERENCES [ProductVariants] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Inventories_Products] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [OrderItems] (
    [Id] int NOT NULL IDENTITY,
    [OrderId] int NOT NULL,
    [ProductId] int NOT NULL,
    [VariantId] int NULL,
    [ProductName] nvarchar(200) NULL,
    [VariantName] nvarchar(200) NULL,
    [ListPrice] decimal(18,2) NULL,
    [Quantity] int NOT NULL,
    [UnitPrice] decimal(18,2) NOT NULL,
    [CostPrice] decimal(18,2) NOT NULL DEFAULT 0.0,
    [DiscountAmount] decimal(18,2) NOT NULL DEFAULT 0.0,
    [DiscountPercent] decimal(18,2) NOT NULL DEFAULT 0.0,
    [TaxAmount] decimal(18,2) NOT NULL DEFAULT 0.0,
    [SubTotal] decimal(18,2) NOT NULL,
    [SKU] nvarchar(100) NULL,
    [SerialNumber] nvarchar(100) NULL,
    [Status] nvarchar(50) NOT NULL DEFAULT N'Pending',
    [Notes] nvarchar(500) NULL,
    CONSTRAINT [PK__OrderIte__3214EC079E5D0449] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_OrderItems_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_OrderItems_ProductVariants] FOREIGN KEY ([VariantId]) REFERENCES [ProductVariants] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK__OrderItem__Produ__52593CB8] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [ProductVariantValueMap] (
    [VariantId] int NOT NULL,
    [AttributeValueId] int NOT NULL,
    CONSTRAINT [PK_ProductVariantValueMap] PRIMARY KEY ([VariantId], [AttributeValueId]),
    CONSTRAINT [FK_PVVM_Values] FOREIGN KEY ([AttributeValueId]) REFERENCES [ProductAttributeValues] ([Id]),
    CONSTRAINT [FK_PVVM_Variants] FOREIGN KEY ([VariantId]) REFERENCES [ProductVariants] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [ShoppingCartItems] (
    [Id] int NOT NULL IDENTITY,
    [ShoppingCartId] int NOT NULL,
    [ProductId] int NOT NULL,
    [VariantId] int NULL,
    [Quantity] int NOT NULL DEFAULT 1,
    [AddedAt] datetime NOT NULL DEFAULT ((getdate())),
    [UnitPrice] decimal(18,2) NOT NULL,
    CONSTRAINT [PK__ShoppingCartItems__3214EC07] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ShoppingCartItems_ProductVariants] FOREIGN KEY ([VariantId]) REFERENCES [ProductVariants] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ShoppingCartItems_Products] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_ShoppingCartItems_ShoppingCarts] FOREIGN KEY ([ShoppingCartId]) REFERENCES [ShoppingCarts] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [InventoryHistories] (
    [Id] int NOT NULL IDENTITY,
    [InventoryId] int NOT NULL,
    [TransactionType] nvarchar(50) NOT NULL,
    [Quantity] int NOT NULL,
    [UnitCost] decimal(18,2) NOT NULL,
    [TransactionDate] datetime NOT NULL DEFAULT ((getdate())),
    [ReferenceId] int NULL,
    [ReferenceType] nvarchar(50) NULL,
    [Notes] nvarchar(500) NULL,
    [CreatedBy] nvarchar(100) NULL,
    CONSTRAINT [PK__InventoryHistories__3214EC07] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_InventoryHistories_Inventories] FOREIGN KEY ([InventoryId]) REFERENCES [Inventories] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [StocktakeItems] (
    [Id] int NOT NULL IDENTITY,
    [SessionId] int NOT NULL,
    [InventoryId] int NOT NULL,
    [ProductId] int NOT NULL,
    [SystemQuantity] int NOT NULL,
    [CountedQuantity] int NULL,
    [AdjustedQuantity] int NULL,
    [Note] nvarchar(500) NULL,
    [CountedByUserId] int NULL,
    [CountedAt] datetime2 NULL,
    CONSTRAINT [PK_StocktakeItems] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_StocktakeItems_Inventories] FOREIGN KEY ([InventoryId]) REFERENCES [Inventories] ([Id]),
    CONSTRAINT [FK_StocktakeItems_Products] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]),
    CONSTRAINT [FK_StocktakeItems_Sessions] FOREIGN KEY ([SessionId]) REFERENCES [StocktakeSessions] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [ReturnRequests] (
    [Id] int NOT NULL IDENTITY,
    [OrderId] int NOT NULL,
    [OrderItemId] int NULL,
    [UserId] int NULL,
    [Reason] nvarchar(255) NOT NULL,
    [Status] nvarchar(50) NOT NULL DEFAULT N'Pending',
    [RequestedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [ResolvedAt] datetime2 NULL,
    [ResolvedBy] nvarchar(100) NULL,
    [Notes] nvarchar(1000) NULL,
    CONSTRAINT [PK_ReturnRequests] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ReturnRequests_OrderItems_OrderItemId] FOREIGN KEY ([OrderItemId]) REFERENCES [OrderItems] ([Id]) ON DELETE SET NULL,
    CONSTRAINT [FK_ReturnRequests_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ReturnRequests_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE SET NULL
);
GO


CREATE TABLE [WarrantyCertificates] (
    [Id] int NOT NULL IDENTITY,
    [WarrantyCode] nvarchar(50) NOT NULL,
    [OrderId] int NOT NULL,
    [OrderItemId] int NOT NULL,
    [ProductId] int NOT NULL,
    [UserId] int NULL,
    [SerialNumber] nvarchar(100) NULL,
    [ProductName] nvarchar(255) NOT NULL,
    [PurchaseDate] datetime NOT NULL,
    [WarrantyMonths] int NOT NULL DEFAULT 24,
    [StartDate] datetime NOT NULL,
    [EndDate] datetime NOT NULL,
    [Status] nvarchar(50) NOT NULL DEFAULT N'Active',
    [Notes] nvarchar(500) NULL,
    [CreatedAt] datetime NOT NULL DEFAULT ((getdate())),
    CONSTRAINT [PK_WarrantyCertificates] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Warranty_OrderItems] FOREIGN KEY ([OrderItemId]) REFERENCES [OrderItems] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Warranty_Orders] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Warranty_Products] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Warranty_Users] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE SET NULL
);
GO


CREATE TABLE [RefundTransactions] (
    [Id] int NOT NULL IDENTITY,
    [OrderId] int NOT NULL,
    [PaymentTransactionId] int NULL,
    [ReturnRequestId] int NULL,
    [Amount] decimal(18,2) NOT NULL,
    [Status] nvarchar(50) NOT NULL DEFAULT N'Pending',
    [RefundMethod] nvarchar(50) NULL,
    [ProcessedAt] datetime2 NULL,
    [Notes] nvarchar(500) NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_RefundTransactions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_RefundTransactions_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_RefundTransactions_PaymentTransactions_PaymentTransactionId] FOREIGN KEY ([PaymentTransactionId]) REFERENCES [PaymentTransactions] ([Id]) ON DELETE SET NULL,
    CONSTRAINT [FK_RefundTransactions_Return] FOREIGN KEY ([ReturnRequestId]) REFERENCES [ReturnRequests] ([Id]) ON DELETE SET NULL
);
GO


IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'Description', N'DisplayOrder', N'Icon', N'IsActive', N'Name', N'UpdatedAt') AND [object_id] = OBJECT_ID(N'[ProductGroups]'))
    SET IDENTITY_INSERT [ProductGroups] ON;
INSERT INTO [ProductGroups] ([Id], [Code], [CreatedAt], [Description], [DisplayOrder], [Icon], [IsActive], [Name], [UpdatedAt])
VALUES (1, 'laptop', '2026-12-18T00:00:00.0000000Z', N'Laptop văn phòng, gaming, đồ họa và máy trạm.', 1, 'laptop', CAST(1 AS bit), N'Laptop', NULL),
(2, 'pc', '2026-12-18T00:00:00.0000000Z', N'Máy tính để bàn lắp sẵn cho chơi game và làm việc.', 2, 'pc-case', CAST(1 AS bit), N'PC Gaming', NULL),
(3, 'ghe-gaming', '2026-12-18T00:00:00.0000000Z', N'Ghế gaming và ghế công thái học.', 3, 'armchair', CAST(1 AS bit), N'Ghế gaming', NULL),
(4, 'chuot', '2026-12-18T00:00:00.0000000Z', N'Chuột gaming, chuột không dây và chuột công thái học.', 4, 'mouse', CAST(1 AS bit), N'Chuột máy tính', NULL),
(5, 'ban-phim', '2026-12-18T00:00:00.0000000Z', N'Bàn phím cơ, bàn phím không dây.', 5, 'keyboard', CAST(1 AS bit), N'Bàn phím', NULL);
IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'Description', N'DisplayOrder', N'Icon', N'IsActive', N'Name', N'UpdatedAt') AND [object_id] = OBJECT_ID(N'[ProductGroups]'))
    SET IDENTITY_INSERT [ProductGroups] OFF;
GO


IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'IsActive', N'Name') AND [object_id] = OBJECT_ID(N'[Roles]'))
    SET IDENTITY_INSERT [Roles] ON;
INSERT INTO [Roles] ([Id], [Code], [IsActive], [Name])
VALUES (4, N'SUPER_ADMIN', CAST(1 AS bit), N'SUPER ADMIN'),
(5, N'SALES', CAST(1 AS bit), N'Sales'),
(6, N'CUSTOMER', CAST(1 AS bit), N'Customer'),
(7, N'ADMIN', CAST(1 AS bit), N'Admin'),
(8, N'MANAGER', CAST(1 AS bit), N'Manager'),
(9, N'WAREHOUSE', CAST(1 AS bit), N'Warehouse'),
(10, N'SUPPORT', CAST(1 AS bit), N'Support'),
(11, N'MODERATOR', CAST(1 AS bit), N'Moderator'),
(12, N'VIP', CAST(1 AS bit), N'VIP'),
(13, N'PARTNER', CAST(1 AS bit), N'Partner'),
(14, N'IT', CAST(1 AS bit), N'IT'),
(15, N'STOCK_AUDITOR', CAST(1 AS bit), N'Stock Auditor');
IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'IsActive', N'Name') AND [object_id] = OBJECT_ID(N'[Roles]'))
    SET IDENTITY_INSERT [Roles] OFF;
GO


CREATE INDEX [IX_ActivityLogs_User_Event] ON [ActivityLogs] ([UserId], [EventType], [CreatedAt] DESC);
GO


CREATE INDEX [IX_AuditLogs_CreatedAt] ON [AuditLogs] ([CreatedAt]);
GO


CREATE INDEX [IX_AuditLogs_Entity] ON [AuditLogs] ([EntityName], [EntityId]);
GO


CREATE INDEX [IX_AuditLogs_UserId] ON [AuditLogs] ([UserId]);
GO


CREATE UNIQUE INDEX [UX_Brands_Slug] ON [Brands] ([Slug]) WHERE [Slug] IS NOT NULL;
GO


CREATE INDEX [IX_Categories_GroupId] ON [Categories] ([GroupId]);
GO


CREATE INDEX [IX_Categories_Parent_Display] ON [Categories] ([ParentId], [DisplayOrder]);
GO


CREATE UNIQUE INDEX [UX_Categories_Parent_Name] ON [Categories] ([ParentId], [Name]) WHERE [IsDeleted] = 0;
GO


CREATE UNIQUE INDEX [UX_Categories_Slug] ON [Categories] ([Slug]) WHERE [IsDeleted] = 0;
GO


CREATE INDEX [IX_CategoryAttributes_AttributeId] ON [CategoryAttributes] ([AttributeId]);
GO


CREATE INDEX [IX_CategoryAttributes_CategoryId] ON [CategoryAttributes] ([CategoryId]);
GO


CREATE UNIQUE INDEX [UX_CategoryAttributes_Group_Category_Attribute] ON [CategoryAttributes] ([GroupId], [CategoryId], [AttributeId]);
GO


CREATE UNIQUE INDEX [UX_Coupons_Code] ON [Coupons] ([Code]);
GO


CREATE INDEX [IX_CouponUsages_CouponId] ON [CouponUsages] ([CouponId]);
GO


CREATE INDEX [IX_CouponUsages_OrderId] ON [CouponUsages] ([OrderId]);
GO


CREATE INDEX [IX_CouponUsages_User] ON [CouponUsages] ([UserId]);
GO


CREATE INDEX [IX_GiftDistributions_GiftId] ON [GiftDistributions] ([GiftId]);
GO


CREATE INDEX [IX_GiftDistributions_OrderId] ON [GiftDistributions] ([OrderId]);
GO


CREATE INDEX [IX_Inventories_ProductId] ON [Inventories] ([ProductId]);
GO


CREATE UNIQUE INDEX [UX_Inventories_Product_NoVariant] ON [Inventories] ([ProductId]) WHERE [VariantId] IS NULL;
GO


CREATE UNIQUE INDEX [UX_Inventories_Variant] ON [Inventories] ([VariantId]) WHERE [VariantId] IS NOT NULL;
GO


CREATE INDEX [IX_InventoryHistories_InventoryId] ON [InventoryHistories] ([InventoryId]);
GO


CREATE UNIQUE INDEX [UX_LoyaltyTiers_Name] ON [LoyaltyTiers] ([Name]);
GO


CREATE INDEX [IX_Notifications_User_Unread] ON [Notifications] ([UserId], [IsRead]);
GO


CREATE INDEX [IX_OrderHistories_OrderId] ON [OrderHistories] ([OrderId]);
GO


CREATE INDEX [IX_OrderItems_OrderId] ON [OrderItems] ([OrderId]);
GO


CREATE INDEX [IX_OrderItems_ProductId] ON [OrderItems] ([ProductId]);
GO


CREATE INDEX [IX_OrderItems_VariantId] ON [OrderItems] ([VariantId]);
GO


CREATE INDEX [IX_Orders_OrderDate] ON [Orders] ([OrderDate]);
GO


CREATE INDEX [IX_Orders_ShippingAddressId] ON [Orders] ([ShippingAddressId]);
GO


CREATE INDEX [IX_Orders_Status] ON [Orders] ([Status]);
GO


CREATE INDEX [IX_Orders_UserId] ON [Orders] ([UserId]);
GO


CREATE UNIQUE INDEX [UX_Orders_OrderNumber] ON [Orders] ([OrderNumber]);
GO


CREATE UNIQUE INDEX [UX_Orders_User_IdempotencyKey] ON [Orders] ([UserId], [IdempotencyKey]) WHERE [IdempotencyKey] IS NOT NULL;
GO


CREATE INDEX [IX_PaymentTransactions_OrderId] ON [PaymentTransactions] ([OrderId]);
GO


CREATE INDEX [IX_PointTransactions_OrderId] ON [PointTransactions] ([OrderId]);
GO


CREATE INDEX [IX_PointTransactions_UserId] ON [PointTransactions] ([UserId]);
GO


CREATE INDEX [IX_Posts_AuthorUserId] ON [Posts] ([AuthorUserId]);
GO


CREATE INDEX [IX_Posts_Status_Published] ON [Posts] ([Status], [PublishedAt]);
GO


CREATE UNIQUE INDEX [UX_Posts_Slug] ON [Posts] ([Slug]);
GO


CREATE UNIQUE INDEX [UX_ProductAttributes_Slug] ON [ProductAttributes] ([Slug]);
GO


CREATE UNIQUE INDEX [UX_PAV_Attribute_Slug] ON [ProductAttributeValues] ([AttributeId], [Slug]) WHERE [Slug] IS NOT NULL;
GO


CREATE UNIQUE INDEX [UX_PAV_Attribute_Value] ON [ProductAttributeValues] ([AttributeId], [Value]);
GO


CREATE INDEX [IX_ProductComments_ParentCommentId] ON [ProductComments] ([ParentCommentId]);
GO


CREATE INDEX [IX_ProductComments_ProductId] ON [ProductComments] ([ProductId]);
GO


CREATE INDEX [IX_ProductComments_UserId] ON [ProductComments] ([UserId]);
GO


CREATE INDEX [IX_ProductGifts_GiftId] ON [ProductGifts] ([GiftId]);
GO


CREATE INDEX [IX_ProductGifts_GiftProductId] ON [ProductGifts] ([GiftProductId]);
GO


CREATE INDEX [IX_ProductGifts_Product_GiftId] ON [ProductGifts] ([ProductId], [GiftId]) WHERE [GiftId] IS NOT NULL;
GO


CREATE INDEX [IX_ProductGifts_Product_LegacyGift] ON [ProductGifts] ([ProductId], [GiftProductId]) WHERE [GiftProductId] IS NOT NULL;
GO


CREATE UNIQUE INDEX [UX_ProductGroups_Code] ON [ProductGroups] ([Code]);
GO


CREATE INDEX [IX_ProductImages_ProductId] ON [ProductImages] ([ProductId]);
GO


CREATE INDEX [IX_ProductImages_ProductId_IsMain] ON [ProductImages] ([ProductId], [IsMain]);
GO


CREATE INDEX [IX_ProductImages_SysFileId] ON [ProductImages] ([SysFileId]);
GO


CREATE INDEX [IX_ProductReviews_ProductId] ON [ProductReviews] ([ProductId]);
GO


CREATE INDEX [IX_ProductReviews_UserId] ON [ProductReviews] ([UserId]);
GO


CREATE INDEX [IX_Products_BrandId] ON [Products] ([BrandId]);
GO


CREATE INDEX [IX_Products_CategoryId] ON [Products] ([CategoryId]);
GO


CREATE INDEX [IX_Products_IsActive] ON [Products] ([IsActive]);
GO


CREATE UNIQUE INDEX [IX_Products_Slug] ON [Products] ([Slug]);
GO


CREATE INDEX [IX_ProductSpecifications_ProductId] ON [ProductSpecifications] ([ProductId]);
GO


CREATE INDEX [IX_ProductSpecValues_Attribute_Number] ON [ProductSpecValues] ([AttributeId], [NumberValue]);
GO


CREATE INDEX [IX_ProductSpecValues_Attribute_Value] ON [ProductSpecValues] ([AttributeId], [AttributeValueId]);
GO


CREATE INDEX [IX_ProductSpecValues_AttributeValueId] ON [ProductSpecValues] ([AttributeValueId]);
GO


CREATE UNIQUE INDEX [UX_ProductSpecValues_Product_Attribute_Single] ON [ProductSpecValues] ([ProductId], [AttributeId]) WHERE [AttributeValueId] IS NULL;
GO


CREATE UNIQUE INDEX [UX_ProductSpecValues_Product_Attribute_Value] ON [ProductSpecValues] ([ProductId], [AttributeId], [AttributeValueId]) WHERE [AttributeValueId] IS NOT NULL;
GO


CREATE INDEX [IX_ProductTagMap_TagId] ON [ProductTagMap] ([TagId]);
GO


CREATE UNIQUE INDEX [UX_ProductTags_Slug] ON [ProductTags] ([Slug]);
GO


CREATE INDEX [IX_ProductVariants_ImageId] ON [ProductVariants] ([ImageId]);
GO


CREATE INDEX [IX_ProductVariants_ProductId] ON [ProductVariants] ([ProductId]);
GO


CREATE UNIQUE INDEX [UX_ProductVariants_Barcode] ON [ProductVariants] ([Barcode]) WHERE [Barcode] IS NOT NULL;
GO


CREATE UNIQUE INDEX [UX_ProductVariants_Product_Default] ON [ProductVariants] ([ProductId]) WHERE [IsDefault] = 1;
GO


CREATE UNIQUE INDEX [UX_ProductVariants_SKU] ON [ProductVariants] ([SKU]);
GO


CREATE INDEX [IX_ProductVariantValueMap_AttributeValueId] ON [ProductVariantValueMap] ([AttributeValueId]);
GO


CREATE INDEX [IX_RefundTransactions_OrderId] ON [RefundTransactions] ([OrderId]);
GO


CREATE INDEX [IX_RefundTransactions_PaymentTransactionId] ON [RefundTransactions] ([PaymentTransactionId]);
GO


CREATE INDEX [IX_RefundTransactions_ReturnRequestId] ON [RefundTransactions] ([ReturnRequestId]);
GO


CREATE INDEX [IX_ReturnRequests_OrderId] ON [ReturnRequests] ([OrderId]);
GO


CREATE INDEX [IX_ReturnRequests_OrderItemId] ON [ReturnRequests] ([OrderItemId]);
GO


CREATE INDEX [IX_ReturnRequests_UserId] ON [ReturnRequests] ([UserId]);
GO


CREATE INDEX [IX_ShoppingCartItems_ProductId] ON [ShoppingCartItems] ([ProductId]);
GO


CREATE INDEX [IX_ShoppingCartItems_ShoppingCartId] ON [ShoppingCartItems] ([ShoppingCartId]);
GO


CREATE INDEX [IX_ShoppingCartItems_VariantId] ON [ShoppingCartItems] ([VariantId]);
GO


CREATE UNIQUE INDEX [UX_ShoppingCartItems_Cart_Product_NoVariant] ON [ShoppingCartItems] ([ShoppingCartId], [ProductId]) WHERE [VariantId] IS NULL;
GO


CREATE UNIQUE INDEX [UX_ShoppingCartItems_Cart_Variant] ON [ShoppingCartItems] ([ShoppingCartId], [VariantId]) WHERE [VariantId] IS NOT NULL;
GO


CREATE INDEX [IX_ShoppingCarts_UserId] ON [ShoppingCarts] ([UserId]);
GO


CREATE INDEX [IX_StocktakeItems_InventoryId] ON [StocktakeItems] ([InventoryId]);
GO


CREATE INDEX [IX_StocktakeItems_ProductId] ON [StocktakeItems] ([ProductId]);
GO


CREATE UNIQUE INDEX [UX_StocktakeItems_Session_Inventory] ON [StocktakeItems] ([SessionId], [InventoryId]);
GO


CREATE INDEX [IX_StocktakeSessions_CreatedByUserId] ON [StocktakeSessions] ([CreatedByUserId]);
GO


CREATE INDEX [IX_StocktakeSessions_ReviewedByUserId] ON [StocktakeSessions] ([ReviewedByUserId]);
GO


CREATE INDEX [IX_StocktakeSessions_Status] ON [StocktakeSessions] ([Status], [CreatedAt]);
GO


CREATE INDEX [IX_StocktakeSessions_SubmittedByUserId] ON [StocktakeSessions] ([SubmittedByUserId]);
GO


CREATE UNIQUE INDEX [UX_StocktakeSessions_Code] ON [StocktakeSessions] ([Code]);
GO


CREATE INDEX [IX_SupplierOrderItems_ProductId] ON [SupplierOrderItems] ([ProductId]);
GO


CREATE INDEX [IX_SupplierOrderItems_SupplierOrderId] ON [SupplierOrderItems] ([SupplierOrderId]);
GO


CREATE INDEX [IX_SupplierOrders_SupplierId] ON [SupplierOrders] ([SupplierId]);
GO


CREATE UNIQUE INDEX [UX_SupplierOrders_PurchaseNumber] ON [SupplierOrders] ([PurchaseNumber]);
GO


CREATE UNIQUE INDEX [UX_UserAddresses_DefaultPerUser] ON [UserAddresses] ([UserId], [IsDefault]) WHERE [IsDefault] = 1;
GO


CREATE INDEX [IX_UserLoyalty_TierId] ON [UserLoyalty] ([TierId]);
GO


CREATE INDEX [IX_Users_IsActive] ON [Users] ([IsActive]);
GO


CREATE INDEX [IX_Users_LastLoginAt] ON [Users] ([LastLoginAt]);
GO


CREATE INDEX [IX_Users_RoleId] ON [Users] ([RoleId]);
GO


CREATE UNIQUE INDEX [UQ__Users__A9D10534BCF0AE75] ON [Users] ([Email]);
GO


CREATE UNIQUE INDEX [UX_UserWallets_UserId] ON [UserWallets] ([UserId]);
GO


CREATE INDEX [IX_WalletRedeemCodes_UsedByUserId] ON [WalletRedeemCodes] ([UsedByUserId]);
GO


CREATE UNIQUE INDEX [UX_WalletRedeemCodes_Code] ON [WalletRedeemCodes] ([Code]);
GO


CREATE INDEX [IX_WalletTransactions_CreatedAt] ON [WalletTransactions] ([CreatedAt]);
GO


CREATE INDEX [IX_WalletTransactions_Reference] ON [WalletTransactions] ([ReferenceType], [ReferenceId]);
GO


CREATE INDEX [IX_WalletTransactions_UserId] ON [WalletTransactions] ([UserId]);
GO


CREATE INDEX [IX_WalletTransactions_WalletId] ON [WalletTransactions] ([WalletId]);
GO


CREATE INDEX [IX_WarrantyCertificates_OrderId] ON [WarrantyCertificates] ([OrderId]);
GO


CREATE INDEX [IX_WarrantyCertificates_ProductId] ON [WarrantyCertificates] ([ProductId]);
GO


CREATE INDEX [IX_WarrantyCertificates_Serial] ON [WarrantyCertificates] ([SerialNumber]);
GO


CREATE INDEX [IX_WarrantyCertificates_UserId] ON [WarrantyCertificates] ([UserId]);
GO


CREATE UNIQUE INDEX [UQ_WarrantyCertificates_Code] ON [WarrantyCertificates] ([WarrantyCode]);
GO


CREATE UNIQUE INDEX [UQ_WarrantyCertificates_OrderItemId] ON [WarrantyCertificates] ([OrderItemId]);
GO


CREATE INDEX [IX_Wishlists_ProductId] ON [Wishlists] ([ProductId]);
GO


CREATE UNIQUE INDEX [UX_Wishlists_User_Product] ON [Wishlists] ([UserId], [ProductId]);
GO


