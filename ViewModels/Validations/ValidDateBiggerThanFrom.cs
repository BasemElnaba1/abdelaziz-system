using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.Validations
{
    public class ValidDateBiggerThanFrom : IValidatableObject
    {
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (EndDate < StartDate)
            {
                yield return
                    new ValidationResult(errorMessage: "EndDate must be greater than StartDate",
                        memberNames: new[] { "EndDate" });
            }
        }
    }
}