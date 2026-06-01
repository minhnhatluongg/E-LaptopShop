using AutoMapper;
using E_LaptopShop.Application.Common.Pagination;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Domain.Repositories;
using MediatR;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace E_LaptopShop.Application.Features.Orders.Queries.GetOrders
{
    public class GetOrdersQueryHandler : IRequestHandler<GetOrdersQuery, PagedResult<OrderSummaryDto>>
    {
        private readonly IOrderRepository _orderRepository;
        private readonly IMapper _mapper;

        public GetOrdersQueryHandler(IOrderRepository orderRepository, IMapper mapper)
        {
            _orderRepository = orderRepository;
            _mapper = mapper;
        }

        public async Task<PagedResult<OrderSummaryDto>> Handle(GetOrdersQuery request, CancellationToken cancellationToken)
        {
            var (orders, totalCount) = await _orderRepository.GetPagedAsync(
                page:        request.Page,
                pageSize:    request.PageSize,
                userId:      request.UserId,
                status:      request.Status,
                searchTerm:  request.SearchTerm,
                fromDate:    request.FromDate,
                toDate:      request.ToDate,
                cancellationToken: cancellationToken
            );

            var dtos = _mapper.Map<IEnumerable<OrderSummaryDto>>(orders);
            return new PagedResult<OrderSummaryDto>(dtos, request.Page, request.PageSize, totalCount);
        }
    }
}
