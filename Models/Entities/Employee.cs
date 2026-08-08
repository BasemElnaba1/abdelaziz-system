using HossamFullAuth.Models.Enums;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;

namespace HossamFullAuth.Models.Entities
{
    public class Employee : BaseModel
    {
        public decimal Salary { get; set; }
        public string PhoneNumber { get; set; }
        public string Name { get; set; }

        public EmployeeType Type { get; set; }


        //[ForeignKey("Project")]
        //public int? ProjectId { get; set; }
        //public Project Project { get; set; }

        public ICollection<Bounce> Bounces { get; set; }
        public Employee()
        {
            Bounces = new HashSet<Bounce>();
        }

    }
}
