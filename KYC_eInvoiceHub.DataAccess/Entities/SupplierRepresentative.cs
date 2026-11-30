using KYC_eInvoiceHub.DataAccess.Enums;

namespace KYC_eInvoiceHub.DataAccess.Entities
{
    public class SupplierRepresentative
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public RepresentativeRole RoleType { get; set; }
        public string? Name { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public bool IsMandatory { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public Supplier Supplier { get; set; } = null!;
    }
}
