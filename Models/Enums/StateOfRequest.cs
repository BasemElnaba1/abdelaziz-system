using System;
using System.Collections.Generic;
using System.Linq;

namespace HossamFullAuth.Models.Enums
{
    public enum StateOfRequest
    {
        //----- case (all) is for Requestreport

        EmailSent = 0,
        inprogress = 1,
        PaidNotCompleted = 2,
        CompletedNotPaid = 3,
        completed = 4,
        all = 5,
        Submitted = 6,
        Approved = 7,
        Rejected = 8,
        SupplierAssigned = 9,
        UnderReview = 10,
        Unassigned = 11,
        Inspection = 12,
        AwaitingApproval = 13

    }
}
