using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.Showroom.Queries.GetAllShowrooms
{
    public class GetAllShowroomsQueryHandler
        : IRequestHandler<GetAllShowroomsQuery, IEnumerable<ShowroomDto>>
    {
        private readonly IShowroomService _service;
        public GetAllShowroomsQueryHandler(IShowroomService service) => _service = service;

        public Task<IEnumerable<ShowroomDto>> Handle(
            GetAllShowroomsQuery request, CancellationToken cancellationToken)
            => _service.GetAllAsync(cancellationToken);
    }
}
