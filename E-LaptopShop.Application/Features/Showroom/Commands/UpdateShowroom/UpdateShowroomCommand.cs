using E_LaptopShop.Application.DTOs;
using MediatR;

namespace E_LaptopShop.Application.Features.Showroom.Commands.UpdateShowroom
{
    public class UpdateShowroomCommand : IRequest<ShowroomDto>
    {
        public int     Id           { get; set; }
        public string  Name         { get; set; } = null!;
        public string  Address      { get; set; } = null!;
        public string? Phone        { get; set; }
        public string? Email        { get; set; }
        public string? OpeningHours { get; set; }
        public string? MapEmbedUrl  { get; set; }
        public bool    IsActive     { get; set; }
        public int     DisplayOrder { get; set; }
    }
}
