namespace E_LaptopShop.Domain.Entities
{
    /// <summary>
    /// Giá trị thông số mô tả của sản phẩm (không tạo biến thể). Một dòng cho mỗi thuộc tính;
    /// riêng kiểu MultiOption có thể nhiều dòng (mỗi dòng một AttributeValueId).
    /// Laptop cũ vẫn giữ ProductSpecification; API đọc ghép hai nguồn.
    /// POCO — xem <c>Infra/Data/Configurations/ProductSpecValueConfiguration.cs</c>.
    /// </summary>
    public class ProductSpecValue
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public int AttributeId { get; set; }
        /// <summary>Với Option/MultiOption: giá trị trong danh sách hợp lệ.</summary>
        public int? AttributeValueId { get; set; }
        public string? TextValue { get; set; }
        public decimal? NumberValue { get; set; }
        public bool? BoolValue { get; set; }
        public int DisplayOrder { get; set; }

        public virtual Product Product { get; set; } = null!;
        public virtual ProductAttribute Attribute { get; set; } = null!;
        public virtual ProductAttributeValue? AttributeValue { get; set; }
    }
}
