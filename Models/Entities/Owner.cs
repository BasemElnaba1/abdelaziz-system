using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("Owner")]
    public class Owner : BaseModel
    {
        public string Name { get; set; }
        public string PhoneNo { get; set; }
        public string OfficeNumber { get; set; }
        public string Address { get; set; }
        public string TrnNo { get; set; }

        //relation//

        public ICollection<Project> Projects { get; set; }
        public ICollection<Tax> Taxes { get; set; }
        public ICollection<BankAccounts> BankAccounts { get; set; }


        public Owner()
        {
            // ReSharper disable once VirtualMemberCallInConstructor
            Projects = new HashSet<Project>();
            Taxes = new HashSet<Tax>();
            BankAccounts = new HashSet<BankAccounts>();
        }
    }
}