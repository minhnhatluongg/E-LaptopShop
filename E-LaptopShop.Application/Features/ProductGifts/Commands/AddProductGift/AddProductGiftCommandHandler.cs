using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.ProductGifts.Commands.AddProductGift
{
    public class AddProductGiftCommandHandler
        : IRequestHandler<AddProductGiftCommand, ProductGiftDto>
    {
        private readonly IProductGiftService _service;

        public AddProductGiftCommandHandler(IProductGiftService service)
        {
            _service = service;
        }

        public Task<ProductGiftDto> Handle(AddProductGiftCommand request, CancellationToken ct)
            => _service.AddAsync(new AddProductGiftDto
            {
                ProductId     = request.ProductId,
                GiftProductId = request.GiftProductId,
                Quantity      = request.Quantity,
                GiftPrice     = request.GiftPrice,
                Note          = request.Note,
                IsActive      = request.IsActive,
            }, request.CreatedBy, ct);
    }
}
