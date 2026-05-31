using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.Showroom.Commands.UpdateShowroom
{
    public class UpdateShowroomCommandHandler : IRequestHandler<UpdateShowroomCommand, ShowroomDto>
    {
        private readonly IShowroomService _service;
        public UpdateShowroomCommandHandler(IShowroomService service) => _service = service;

        public Task<ShowroomDto> Handle(UpdateShowroomCommand request, CancellationToken cancellationToken)
            => _service.UpdateAsync(request.Id, new UpsertShowroomDto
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
