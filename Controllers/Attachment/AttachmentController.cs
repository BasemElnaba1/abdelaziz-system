using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Contract;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Services.Tenant;

namespace HossamFullAuth.Controllers.Attachment;

[Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
[Route("attachments")]
public sealed class AttachmentController : Controller
{
    private readonly ITenantManagerService _tenantManagerService;
    private readonly IContractManagerService _contractManagerService;
    private readonly IPaymentManagerService _paymentManagerService;
    private readonly IFileStorageService _fileStorageService;

    public AttachmentController(
        ITenantManagerService tenantManagerService,
        IContractManagerService contractManagerService,
        IPaymentManagerService paymentManagerService,
        IFileStorageService fileStorageService)
    {
        _tenantManagerService = tenantManagerService;
        _contractManagerService = contractManagerService;
        _paymentManagerService = paymentManagerService;
        _fileStorageService = fileStorageService;
    }

    [HttpGet("tenants/{tenantId:int}/{documentType}")]
    public IActionResult DownloadTenant(int tenantId, string documentType)
    {
        var tenant = _tenantManagerService.Get(tenantId);
        if (tenant == null || !TryParseIdentification(documentType, out var identification))
        {
            return NotFound();
        }

        var storageKey = tenant.TenantIdentifications
            .FirstOrDefault(item => item.Identification == identification)
            ?.AttachmentDocument;
        return Download(storageKey, $"tenant-{tenantId}-{documentType}");
    }

    [HttpGet("contracts/{contractId:int}/{documentType}")]
    public IActionResult DownloadContract(int contractId, string documentType)
    {
        var contract = _contractManagerService.Get(contractId);
        if (contract == null)
        {
            return NotFound();
        }

        var storageKey = documentType.ToLowerInvariant() switch
        {
            "signed" => contract.SignAtt,
            "tawtheeq" => contract.TawtheeqAtt,
            _ => null
        };
        return Download(storageKey, $"contract-{contractId}-{documentType}");
    }

    [HttpGet("terminations/{contractId:int}/{documentType}")]
    public IActionResult DownloadTermination(int contractId, string documentType)
    {
        var termination = _contractManagerService.GetTerminate(contractId);
        if (termination == null)
        {
            return NotFound();
        }

        var storageKey = documentType.ToLowerInvariant() switch
        {
            "tawtheeq" => termination.Tawtheeq,
            "letter" => termination.Letter,
            "addc" => termination.ADDC,
            "payment-approval" => termination.PaymentApproval,
            _ => null
        };
        return Download(storageKey, $"termination-{contractId}-{documentType}");
    }

    [HttpGet("payments/{paymentId:int}/{documentType}")]
    public IActionResult DownloadPayment(int paymentId, string documentType)
    {
        var payment = _paymentManagerService.GetPaymnetIncludeAll(paymentId);
        if (payment == null)
        {
            return NotFound();
        }

        var storageKey = documentType.ToLowerInvariant() switch
        {
            "cheque-copy" => payment.Chqeue?.CopyAtt,
            "cheque-collection" => payment.Chqeue?.DateOfCollectAtt,
            "cheque-bank-statement" => payment.Chqeue?.BankStateAtt,
            "transfer-approval" => payment.Transfer?.TransferApprovalAtt,
            "transfer-bank-statement" => payment.Transfer?.BankStateAtt,
            "cash-bank-statement" => payment.Cash?.BankState,
            "cash-deposit-receipt" => payment.Cash?.DepositRec,
            _ => null
        };
        return Download(storageKey, $"payment-{paymentId}-{documentType}");
    }

    [HttpGet("account-transfers/{transferId:int}/deposit-slip")]
    public async Task<IActionResult> DownloadAccountTransfer(
        int transferId,
        [FromServices] HossamFullAuth.Services.Accounts.IAccountTransferService transferService,
        CancellationToken cancellationToken)
    {
        var storageKey = await transferService.GetAttachmentPathAsync(transferId, cancellationToken);
        return Download(storageKey, $"account-transfer-{transferId}-deposit-slip");
    }

    private IActionResult Download(string? storageKey, string downloadName)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
        {
            return NotFound();
        }

        var storedFile = _fileStorageService.OpenRead(storageKey);
        if (storedFile == null)
        {
            return NotFound();
        }

        var extension = Path.GetExtension(storedFile.FileName);
        return File(storedFile.Stream, storedFile.ContentType, $"{downloadName}{extension}");
    }

    private static bool TryParseIdentification(
        string documentType,
        out Identification identification)
    {
        switch (documentType.ToLowerInvariant())
        {
            case "passport":
                identification = Identification.PassportNo;
                return true;
            case "id":
                identification = Identification.IdNo;
                return true;
            case "license":
                identification = Identification.LicinseNo;
                return true;
            case "trn":
                identification = Identification.TrnNo;
                return true;
            default:
                identification = default;
                return false;
        }
    }
}
