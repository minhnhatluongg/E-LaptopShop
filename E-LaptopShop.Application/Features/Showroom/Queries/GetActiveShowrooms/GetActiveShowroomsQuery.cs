using E_LaptopShop.Application.DTOs;
using MediatR;

namespace E_LaptopShop.Application.Features.Showroom.Queries.GetActiveShowrooms
{
    public class GetActiveShowroomsQuery : IRequest<IEnumerable<ShowroomDto>> { }
}
