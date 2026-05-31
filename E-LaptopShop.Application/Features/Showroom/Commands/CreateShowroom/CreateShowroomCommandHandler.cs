using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.Showroom.Commands.CreateShowroom
{
    public class CreateShowroomCommandHandler : IRequestHandler<CreateShowroomCommand, ShowroomDto>
    {
        private readonly IShowroomService _service;
        public CreateShowroomCommandHandler(IShowroomService service) => _service = service;

        public Task<ShowroomDto> Handle(CreateShowroomCommand request, CancellationToken cancellationToken)
            => _service.CreateAsync(new UpsertShowroomDto
            {
                Name         = request.Name,
                Address      = request.Address,
                Phone        = request.Phone,
                Email        = request.Email,
                OpeningHours = request.OpeningHours,
                MapEmbedUrl  = request.MapEmbedUrl,
                IsActive     = request.IsActive,
                DisplayOrder = request.DisplayOrder,
            }, cancellationToken);
    }
}
