using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Project;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Employee
{
    public class ViewEmployeeViewModel
    {
        public int Id { get; set; }
        [Required]
        public decimal Salary { get; set; }
        [Required]
        public string PhoneNumber { get; set; }
        [Required]
        public string Name { get; set; }
        public EmployeeType Type { get; set; }

        public int? ProjectId { get; set; }
        public ViewProjectViewModel Project { get; set; }
    }
}