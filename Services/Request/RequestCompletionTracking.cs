using HossamFullAuth.Models.Enums;
using RequestEntity = HossamFullAuth.Models.Entities.Request;

namespace HossamFullAuth.Services.Request;

public static class RequestCompletionTracking
{
    public static void ApplyTransition(
        RequestEntity request,
        StateOfRequest previousState,
        DateTime transitionDate)
    {
        if (request.VerifiedAt != null) return;
        if (previousState == request.State)
            return;

        if (request.State == StateOfRequest.completed)
            request.CompletedDate = transitionDate;
        else if (previousState == StateOfRequest.completed)
            request.CompletedDate = null;
    }
}
