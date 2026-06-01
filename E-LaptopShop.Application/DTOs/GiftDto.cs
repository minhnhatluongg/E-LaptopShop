using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace E_LaptopShop.Application.DTOs
{
    // ── Read ──────────────────────────────────────────────────────────────────
    public class GiftDto
    {
        public int     Id               { get; set; }
        public string  Name             { get; set; } = string.Empty;
        public string? Description      { get; set; }
        public string? ThumbnailUrl     { get; set; }
        public int     Stock            { get; set; }
        public int     TotalDistributed { get; set; }
        public bool    IsActive         { get; set; }
        public DateTime CreatedAt       { get; set; }
        public string? CreatedBy        { get; set; }
    }

    // ── Create / Update ───────────────────────────────────────────────────────
    public class UpsertGiftDto
    {
        [Required, MaxLength(200)]
        public string  Name        { get; set; } = string.Empty;
        [MaxLength(500)]
        public string? Description { get; set; }
        [MaxLength(500)]
        public string? ThumbnailUrl { get; set; }
        [Range(0, int.MaxValue)]
        public int     Stock        { get; set; } = 0;
        public bool    IsActive     { get; set; } = true;
    }

    // ── ProductGift (gift attached to product) ────────────────────────────────
    public class ProductGiftItemDto
    {
        public int     Id           { get; set; }
        public int     ProductId    { get; set; }
        public int     GiftId       { get; set; }
        public string  GiftName     { get; set; } = string.Empty;
        public string? GiftImageUrl { get; set; }
        public int     Stock        { get; set; }
        public int     Quantity     { get; set; }
        public decimal GiftPrice    { get; set; }
        public string? Note         { get; set; }
        public bool    IsActive     { get; set; }
    }

    // ── Stats ─────────────────────────────────────────────────────────────────
    public class GiftStatPoint
    {
        public string Label    { get; set; } = string.Empty; // "Jan 2025" or "Q1 2025"
        public int    Quantity { get; set; }
    }

    public class GiftStatsDto
    {
        public int    TotalGifts       { get; set; }
        public int    ActiveGifts      { get; set; }
        public int    TotalDistributed { get; set; }
        public int    LowStock         { get; set; }
        public List<GiftStatPoint> ByMonth   { get; set; } = new();
        public List<GiftStatPoint> ByQuarter { get; set; } = new();
        public List<GiftTopItem>   TopGifts  { get; set; } = new();
    }

    public class GiftTopItem
    {
        public int    GiftId   { get; set; }
        public string Name     { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public int    Distributed { get; set; }
    }
}
