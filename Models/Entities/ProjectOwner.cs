using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.Models.Entities;

public class ProjectOwner
{
    public int ProjectId { get; set; }

    public Project Project { get; set; } = null!;

    public int OwnerId { get; set; }

    public Owner Owner { get; set; } = null!;

    [Range(typeof(decimal), "0.01", "100")]
    public decimal OwnershipPercentage { get; set; }
}
