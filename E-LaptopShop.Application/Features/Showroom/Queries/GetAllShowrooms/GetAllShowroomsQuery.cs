using E_LaptopShop.Application.DTOs;
using MediatR;

namespace E_LaptopShop.Application.Features.Showroom.Queries.GetAllShowrooms
{
    /// <summary>Admin — bao gồm cả showroom đang ẩn.</summary>
    public class GetAllShowroomsQuery : IRequest<IEnumerable<ShowroomDto>> { }
}
