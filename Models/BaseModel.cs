using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HossamFullAuth.Models;

namespace HossamFullAuth.Models
{
    public class BaseModel
    {
        [Key]
        [Column(Order = 0)]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Display(Name = "Create Date")] public DateTime CreateDate { get; private set; } = DateTime.Now;

        [Display(Name = "Updated Date")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public DateTime? UpdatedDate { get; set; }

        [Display(Name = "Is Deleted")]
        // ReSharper disable once RedundantDefaultMemberInitializer
        public bool IsDeleted { get; set; } = false;

        [ForeignKey("CreatedBy")] public string CreatedByUser { get; set; }

        public Users CreatedBy { get; set; }

        [ForeignKey("UpdatedBy")] public string UpdatedByUser { get; set; }

        public Users UpdatedBy { get; set; }
    }
}
