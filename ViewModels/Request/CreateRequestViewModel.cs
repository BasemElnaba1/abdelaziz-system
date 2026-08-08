using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Request
{
    public class CreateRequestViewModel : ViewRequestViewModel
    {
        public CreateRequestViewModel()
        {
            Date = DateTime.Now;
            State = Models.Enums.StateOfRequest.inprogress;
        }
    }
}