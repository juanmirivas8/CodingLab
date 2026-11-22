CREATE TABLE [tenancy].[Brands]
(
    [Id]                 UNIQUEIDENTIFIER NOT NULL,
    [OrganizationId]     UNIQUEIDENTIFIER NOT NULL,
    [Name]               NVARCHAR(200)    NOT NULL,
    [IsActive]           BIT              NOT NULL,
    -- Locale defaults copied to new Locations (not live-linked).
    [DefaultLanguage]    NVARCHAR(35)     NOT NULL,
    [SupportedLanguages] NVARCHAR(MAX)    NOT NULL, -- JSON array of BCP 47 tags
    [Currency]           NVARCHAR(3)      NOT NULL, -- ISO 4217
    [TimeZone]           NVARCHAR(64)     NOT NULL, -- IANA
    [TaxDisplayMode]     NVARCHAR(20)     NOT NULL,
    [CreatedAt]          DATETIMEOFFSET   NOT NULL,
    CONSTRAINT [PK_Brands] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_Brands_Id_OrganizationId] UNIQUE ([Id], [OrganizationId]),
    CONSTRAINT [FK_Brands_Organizations] FOREIGN KEY ([OrganizationId]) REFERENCES [tenancy].[Organizations] ([Id]),
    CONSTRAINT [CK_Brands_TaxDisplayMode] CHECK ([TaxDisplayMode] IN (N'TaxInclusive', N'TaxExclusive'))
);
GO
CREATE INDEX [IX_Brands_OrganizationId] ON [tenancy].[Brands] ([OrganizationId]);
GO
