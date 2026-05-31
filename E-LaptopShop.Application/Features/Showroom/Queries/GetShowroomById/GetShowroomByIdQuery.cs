using E_LaptopShop.Application.DTOs;
using MediatR;

namespace E_LaptopShop.Application.Features.Showroom.Queries.GetShowroomById
{
    public class GetShowroomByIdQuery : IRequest<ShowroomDto?>
    {
        public int Id { get; set; }
    }
}
