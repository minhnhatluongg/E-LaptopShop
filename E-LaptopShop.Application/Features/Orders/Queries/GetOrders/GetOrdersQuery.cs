using E_LaptopShop.Application.Common.Pagination;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Domain.Enums;
using MediatR;
using System;

namespace E_LaptopShop.Application.Features.Orders.Queries.GetOrders
{
    public class GetOrdersQuery : IRequest<PagedResult<OrderSummaryDto>>
    {
        public int? UserId { get; set; }
        public OrderStatus? Status { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 15;
        public string? SearchTerm { get; set; }
    }
}
