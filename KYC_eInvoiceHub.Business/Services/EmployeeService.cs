using KYC_eInvoiceHub.Business.DTOs;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace KYC_eInvoiceHub.Business.Services
{
    public class EmployeeService : IEmployeeService
    {
        private readonly IEmployeeRepository _employeeRepository;

        public EmployeeService(IEmployeeRepository employeeRepository)
        {
            _employeeRepository = employeeRepository;
        }

        public async Task<IEnumerable<EmployeeDto>> GetAllEmployeesAsync()
        {
            var employees = await _employeeRepository.GetAllAsync();
            return employees.Select(MapToDto);
        }

        public async Task<EmployeeDto?> GetEmployeeByIdAsync(int id)
        {
            var employee = await _employeeRepository.GetByIdAsync(id);
            return employee == null ? null : MapToDto(employee);
        }

        public async Task<EmployeeDto> CreateEmployeeAsync(CreateEmployeeDto createDto)
        {
            var employee = new Employee
            {
                FirstName = createDto.FirstName.Trim(),
                LastName = createDto.LastName.Trim(),
                Email = createDto.Email.Trim().ToLowerInvariant(),
                Phone = createDto.Phone.Trim(),
                Department = createDto.Department.Trim(),
                Salary = createDto.Salary,
                CreatedDate = DateTime.UtcNow
            };

            var created = await _employeeRepository.CreateAsync(employee);
            return MapToDto(created);
        }

        public async Task<EmployeeDto?> UpdateEmployeeAsync(int id, UpdateEmployeeDto updateDto)
        {
            var existing = await _employeeRepository.GetByIdAsync(id);
            if (existing == null) return null;

            existing.FirstName = updateDto.FirstName.Trim();
            existing.LastName = updateDto.LastName.Trim();
            existing.Email = updateDto.Email.Trim().ToLowerInvariant();
            existing.Phone = updateDto.Phone.Trim();
            existing.Department = updateDto.Department.Trim();
            existing.Salary = updateDto.Salary;

            var updated = await _employeeRepository.UpdateAsync(existing);
            return MapToDto(updated);
        }

        public async Task<bool> DeleteEmployeeAsync(int id)
        {
            return await _employeeRepository.DeleteAsync(id);
        }

        private static EmployeeDto MapToDto(Employee employee) => new EmployeeDto
        {
            EmployeeId = employee.EmployeeId,
            FirstName = employee.FirstName,
            LastName = employee.LastName,
            Email = employee.Email,
            Phone = employee.Phone,
            Department = employee.Department,
            Salary = employee.Salary,
            CreatedDate = employee.CreatedDate
        };
    }
}
