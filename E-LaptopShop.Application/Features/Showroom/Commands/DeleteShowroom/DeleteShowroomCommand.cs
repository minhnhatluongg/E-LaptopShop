using MediatR;

namespace E_LaptopShop.Application.Features.Showroom.Commands.DeleteShowroom
{
    public class DeleteShowroomCommand : IRequest<Unit>
    {
        public int Id { get; set; }
    }
}
