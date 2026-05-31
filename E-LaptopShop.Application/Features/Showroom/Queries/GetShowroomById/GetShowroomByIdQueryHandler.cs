using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.Showroom.Queries.GetShowroomById
{
    public class GetShowroomByIdQueryHandler
        : IRequestHandler<GetShowroomByIdQuery, ShowroomDto?>
    {
        private readonly IShowroomService _service;
        public GetShowroomByIdQueryHandler(IShowroomService service) => _service = service;

        public Task<ShowroomDto?> Handle(
            GetShowroomByIdQuery request, CancellationToken cancellationToken)
            => _service.GetByIdAsync(request.Id, cancellationToken);
    }
}
