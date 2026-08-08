using System;
using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.Validations
{
    public class NotInPast  : ValidationAttribute
    {
        public override bool IsValid(object value)
        {
            // ReSharper disable once RedundantNullableTypeMark
            if (value is DateTime?)
            {
                var date = value as DateTime?;

                if (date.Value >= DateTime.Parse(DateTime.Now.ToShortDateString()))
                {
                    return true;
                }
                else
                {
                    return false;
                }
            }

            return false;
        }
    }
}