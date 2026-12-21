using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Common.Queries;
using Microsoft.AspNetCore.Mvc;

namespace E_LaptopShop.Application.Features.Products.Queries.GetAllProducts
{
    public class GetAllProductsQuery : BasePagedQuery<ProductDto>
    {
        [FromQuery(Name = "categoryId")]
        public int? CategoryId { get; init; }

        [FromQuery(Name = "minPrice")]
        public decimal? MinPrice { get; init; }

        [FromQuery(Name = "maxPrice")]
        public decimal? MaxPrice { get; init; }

        [FromQuery(Name = "inStock")]
        public bool? InStock { get; init; }

        [FromQuery(Name = "brandId")]
        public int? BrandId { get; init; }

        [FromQuery(Name = "isActive")]
        public bool? IsActive { get; init; }

        [FromQuery(Name = "minDiscount")]
        public decimal? MinDiscount { get; init; }

        [FromQuery(Name = "maxDiscount")]
        public decimal? MaxDiscount { get; init; }

        // ── Đa nhóm (cộng thêm) ──
        /// <summary>Mã nhóm: laptop, pc, ghe-gaming, chuot, ban-phim, hoặc all. Bỏ trống: cửa hàng → laptop; quản trị → mọi nhóm.</summary>
        [FromQuery(Name = "group")]
        public string? Group { get; init; }

        /// <summary>Gồm cả danh mục con của categoryId.</summary>
        [FromQuery(Name = "includeSubcategories")]
        public bool IncludeSubcategories { get; init; }

        [FromQuery(Name = "onSale")]
        public bool? OnSale { get; init; }

        /// <summary>Lọc theo giá bán cuối (minPrice/maxPrice giữ nghĩa cũ = giá niêm yết).</summary>
        [FromQuery(Name = "finalPriceMin")]
        public decimal? FinalPriceMin { get; init; }

        [FromQuery(Name = "finalPriceMax")]
        public decimal? FinalPriceMax { get; init; }

        /// <summary>Lặp lại: attr=switch:red,brown &amp;attr=dpi:16000-30000 &amp;attr=hot-swap:true</summary>
        [FromQuery(Name = "attr")]
        public List<string>? Attr { get; init; }

        /// <summary>Controller gán theo quyền products.view; không nhận từ client.</summary>
        [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
        [System.Text.Json.Serialization.JsonIgnore]
        public bool CallerIsStaff { get; set; }

    }
}
