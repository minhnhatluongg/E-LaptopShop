using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.Showroom.Commands.DeleteShowroom
{
    public class DeleteShowroomCommandHandler : IRequestHandler<DeleteShowroomCommand, Unit>
    {
        private readonly IShowroomService _service;
        public DeleteShowroomCommandHandler(IShowroomService service) => _service = service;

        public async Task<Unit> Handle(DeleteShowroomCommand request, CancellationToken cancellationToken)
        {
            await _service.DeleteAsync(request.Id, cancellationToken);
            return Unit.Value;
        }
    }
}
