using AutoMapper;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Domain.Repositories;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace E_LaptopShop.Application.Features.User.Commands.UpdateUser
{
    public class UpdateUserCommandHandler : IRequestHandler<UpdateUserCommand, UserDto>
    {
        private readonly IUserRepository _userRepository;
        private readonly IMapper _mapper;
        private readonly Domain.Repositories.IPasswordHasher _passwordHasher;

        public UpdateUserCommandHandler(
            IUserRepository userRepository,
            IMapper mapper,
            Domain.Repositories.IPasswordHasher passwordHasher)
        {
            _userRepository = userRepository;
            _mapper = mapper;
            _passwordHasher = passwordHasher;
        }

        public async Task<UserDto> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
        {
            var user = await _userRepository.GetByIdAsync(request.Id, cancellationToken)
                       ?? throw new Common.Exceptions.NotFoundException($"Không tìm thấy tài khoản #{request.Id}.");

            // Chép các trường có gửi lên vào bản ghi hiện có (map bỏ qua giá trị null).
            // Trước đây tạo User mới từ command rồi Update toàn bộ: EmailConfirmed, CreatedAt, LastLoginAt...
            // bị ghi đè về mặc định → đổi vai trò xong tài khoản không đăng nhập được.
            var passwordHash = user.PasswordHash;
            _mapper.Map(request, user);
            user.PasswordHash = string.IsNullOrEmpty(request.Password)
                ? passwordHash
                : _passwordHasher.HashPassword(request.Password);

            user.UpdatedAt = DateTime.UtcNow;

            // GetByIdAsync có Include(Role): bỏ navigation để Update() không gắn lại Role cũ
            // (EF sẽ đồng bộ RoleId theo navigation → đổi vai trò không có tác dụng) và không UPDATE bảng Roles.
            user.Role = null!;
            await _userRepository.UpdateAsync(user, cancellationToken);

            var updatedUser = await _userRepository.GetByIdAsync(user.Id, cancellationToken) ?? user;
            return _mapper.Map<UserDto>(updatedUser);
        }
    }
}
