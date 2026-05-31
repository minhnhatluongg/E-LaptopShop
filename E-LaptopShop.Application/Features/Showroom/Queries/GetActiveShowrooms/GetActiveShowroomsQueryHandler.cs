using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.Showroom.Queries.GetActiveShowrooms
{
    public class GetActiveShowroomsQueryHandler
        : IRequestHandler<GetActiveShowroomsQuery, IEnumerable<ShowroomDto>>
    {
        private readonly IShowroomService _service;
        public GetActiveShowroomsQueryHandler(IShowroomService service) => _service = service;

        public Task<IEnumerable<ShowroomDto>> Handle(
            GetActiveShowroomsQuery request, CancellationToken cancellationToken)
            => _service.GetAllActiveAsync(cancellationToken);
    }
}
