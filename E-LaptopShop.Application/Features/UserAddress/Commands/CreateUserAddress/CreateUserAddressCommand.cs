using E_LaptopShop.Application.DTOs;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace E_LaptopShop.Application.Features.UserAddress.Commands.CreateUserAddress
{
    public class CreateUserAddressCommand : IRequest<UserAddressDto>
    {
        public int UserId { get; set; }
        public string AddressLine { get; set; } = null!;
        public string City { get; set; } = null!;
        // District/Ward không bắt buộc (sau sát nhập bỏ cấp Quận/Huyện). Phải để nullable —
        // nếu non-nullable, [ApiController] tự coi là [Required] ở bước model-binding → lỗi 400.
        public string? District { get; set; }
        public string FullName { get; set; } = null!;
        public string Phone { get; set; } = null!;
        public string? Ward { get; set; }
        public bool IsDefault { get; set; } = false;
        public string CountryCode { get; set; } = "VN";
        public string? PostalCode { get; set; }

    }
}
