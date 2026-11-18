using System.Net;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Options;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Services.FinancialReconciliation;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.FinancialReconciliation;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PaymentEntity = HossamFullAuth.Models.Entities.Payment;

namespace HossamFullAuth.Tests.Integration.FinancialReconciliation;

public sealed class FinancialReconciliationCaseWorkflowTests
{
    [Fact]
    public async Task Creation_RequiresEvaluatorReview_AndCapturesImmutableSnapshotWithoutFinancialMutation()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var scenario = await SeedScenarioAsync(database.Context);
        var before = await FinancialSnapshotAsync(database.Context);
        var service = Service(database.Context, scenario.Admin1Id, scenario.Storage);

        var review = await service.CreateAsync(scenario.ReviewPaymentId);
        var collected = await service.CreateAsync(scenario.CollectedPaymentId);
        var outstanding = await service.CreateAsync(scenario.OutstandingPaymentId);
        var awaiting = await service.CreateAsync(scenario.AwaitingPaymentId);
        var returned = await service.CreateAsync(scenario.ReturnedPaymentId);

        Assert.True(review.Succeeded);
        Assert.Equal(FinancialReconciliationCaseOperationStatus.NotReviewCandidate, collected.Status);
        Assert.Equal(FinancialReconciliationCaseOperationStatus.NotReviewCandidate, outstanding.Status);
        Assert.Equal(FinancialReconciliationCaseOperationStatus.NotReviewCandidate, awaiting.Status);
        Assert.Equal(FinancialReconciliationCaseOperationStatus.NotReviewCandidate, returned.Status);
        var item = await database.Context.FinancialReconciliationCases.AsNoTracking().SingleAsync();
        Assert.Equal(scenario.ReviewPaymentId, item.PaymentId);
        Assert.Equal(scenario.ReviewChequeId, item.ChequeId);
        Assert.Equal(FinancialReconciliationCaseStatus.Draft, item.Status);
        Assert.Equal(FinancialCollectionStatus.ReviewRequired, item.SnapshotEvaluatorStatus);
        Assert.Equal("LEGACY_CHEQUE_AMBIGUOUS", item.SnapshotEvaluatorReasonCode);
        Assert.Equal(State.ClearPayment, item.SnapshotPaymentState);
        Assert.Equal(ChequeStatus.Received, item.SnapshotChequeStatus);
        Assert.Equal(0, item.SnapshotSettlementJournalCount);
        Assert.Equal(before, await FinancialSnapshotAsync(database.Context));
    }

    [Fact]
    public async Task OneActiveCasePerPayment_IsEnforced_WhileRejectedHistoryIsPreserved()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var scenario = await SeedScenarioAsync(database.Context);
        var creator = Service(database.Context, scenario.Admin1Id, scenario.Storage);
        var reviewer = Service(database.Context, scenario.Admin2Id, scenario.Storage);
        var first = await creator.CreateAsync(scenario.ReviewPaymentId);

        var duplicate = await creator.CreateAsync(scenario.ReviewPaymentId);

        Assert.Equal(FinancialReconciliationCaseOperationStatus.DuplicateActiveCase, duplicate.Status);
        Assert.Equal(first.CaseId, duplicate.CaseId);
        Assert.Single(await database.Context.FinancialReconciliationCases.ToListAsync());

        await CompleteDraftForCurrentStateAsync(database.Context, creator, first.CaseId!.Value);
        var pending = await CurrentCaseAsync(database.Context, first.CaseId.Value);
        var rejected = await reviewer.RejectAsync(new FinancialReconciliationRejectionForm
        {
            CaseId = pending.Id,
            Version = pending.Version,
            RejectionReason = "Historical evidence is not sufficient."
        });
        Assert.True(rejected.Succeeded);

        var replacement = await creator.CreateAsync(scenario.ReviewPaymentId);

        Assert.True(replacement.Succeeded);
        var cases = await database.Context.FinancialReconciliationCases.AsNoTracking()
            .OrderBy(item => item.Id).ToListAsync();
        Assert.Equal(2, cases.Count);
        Assert.Equal(FinancialReconciliationCaseStatus.Rejected, cases[0].Status);
        Assert.Equal(FinancialReconciliationCaseStatus.Draft, cases[1].Status);
    }

    [Fact]
    public async Task ConcurrentCreateRequests_CommitExactlyOneActiveCase()
    {
        var databasePath = Path.Combine(
            Path.GetTempPath(),
            $"financial-reconciliation-create-{Guid.NewGuid():N}.db");
        var options = FileDatabaseOptions(databasePath);
        try
        {
            Scenario scenario;
            await using (var seedContext = new AppDbContext(
                             options,
                             new TestCurrentUser(TestDataBuilder.AuditUserId, ApplicationRoles.Admin)))
            {
                await seedContext.Database.EnsureCreatedAsync();
                scenario = await SeedScenarioAsync(seedContext);
            }

            await using var firstContext = new AppDbContext(
                options,
                new TestCurrentUser(scenario.Admin1Id, ApplicationRoles.Admin));
            await using var secondContext = new AppDbContext(
                options,
                new TestCurrentUser(scenario.Admin2Id, ApplicationRoles.Admin));
            var first = Service(firstContext, scenario.Admin1Id, scenario.Storage);
            var second = Service(secondContext, scenario.Admin2Id, scenario.Storage);

            var results = await Task.WhenAll(
                first.CreateAsync(scenario.ReviewPaymentId),
                second.CreateAsync(scenario.ReviewPaymentId));

            Assert.Single(results, result => result.Succeeded);
            Assert.Single(results, result =>
                result.Status == FinancialReconciliationCaseOperationStatus.DuplicateActiveCase);
            await using var verifyContext = new AppDbContext(options);
            Assert.Single(await verifyContext.FinancialReconciliationCases.AsNoTracking().ToListAsync());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            DeleteSqliteFiles(databasePath);
        }
    }

    [Fact]
    public async Task DecisionEvidenceSubmitAndApproval_AreCaseOnlyAndEnforceSeparationOfDuties()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var scenario = await SeedScenarioAsync(database.Context);
        var before = await FinancialSnapshotAsync(database.Context);
        var creator = Service(database.Context, scenario.Admin1Id, scenario.Storage);
        var reviewer = Service(database.Context, scenario.Admin2Id, scenario.Storage);
        var created = await creator.CreateAsync(scenario.ReviewPaymentId);
        var item = await CurrentCaseAsync(database.Context, created.CaseId!.Value);

        var invalidCombination = await creator.UpdateDecisionAsync(new FinancialReconciliationDecisionForm
        {
            CaseId = item.Id,
            Version = item.Version,
            IssueType = FinancialReconciliationIssueType.AmountMismatch,
            ProposedDecision = FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted,
            PostingKnowledge = FinancialReconciliationPostingKnowledge.ConfirmedAlreadyPosted,
            Notes = "Invalid issue classification."
        });
        Assert.Equal(FinancialReconciliationCaseOperationStatus.ValidationFailed, invalidCombination.Status);

        item = await CurrentCaseAsync(database.Context, item.Id);
        var updated = await creator.UpdateDecisionAsync(new FinancialReconciliationDecisionForm
        {
            CaseId = item.Id,
            Version = item.Version,
            IssueType = FinancialReconciliationIssueType.LegacyChequeStatusConflict,
            ProposedDecision = FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted,
            PostingKnowledge = FinancialReconciliationPostingKnowledge.ConfirmedAlreadyPosted,
            ProposedBankAccountId = scenario.AccountId,
            ProposedSettlementDate = new DateTime(2026, 3, 5),
            Notes = "Bank evidence confirms that the historical clearance had already been posted."
        });
        Assert.True(updated.Succeeded);
        Assert.Equal(scenario.AccountBalance, await AccountBalanceAsync(database.Context, scenario.AccountId));

        item = await CurrentCaseAsync(database.Context, item.Id);
        var incomplete = await creator.SubmitAsync(new FinancialReconciliationTransitionForm
            { CaseId = item.Id, Version = item.Version });
        Assert.Equal(FinancialReconciliationCaseOperationStatus.ValidationFailed, incomplete.Status);

        item = await CurrentCaseAsync(database.Context, item.Id);
        var evidence = await creator.AddEvidenceAsync(new FinancialReconciliationEvidenceUploadForm
        {
            CaseId = item.Id,
            Version = item.Version,
            EvidenceType = FinancialReconciliationEvidenceType.BankStatement,
            File = Pdf("historical-bank-statement.pdf"),
            Notes = "Reviewed bank statement."
        });
        Assert.True(evidence.Succeeded);

        item = await CurrentCaseAsync(database.Context, item.Id);
        var submitted = await creator.SubmitAsync(new FinancialReconciliationTransitionForm
            { CaseId = item.Id, Version = item.Version });
        Assert.True(submitted.Succeeded);
        item = await CurrentCaseAsync(database.Context, item.Id);
        Assert.Equal(FinancialReconciliationCaseStatus.PendingApproval, item.Status);
        Assert.NotNull(item.SubmittedDate);

        var selfApproval = await creator.ApproveAsync(new FinancialReconciliationTransitionForm
            { CaseId = item.Id, Version = item.Version });
        Assert.Equal(FinancialReconciliationCaseOperationStatus.SeparationOfDutiesViolation, selfApproval.Status);

        item = await CurrentCaseAsync(database.Context, item.Id);
        var approved = await reviewer.ApproveAsync(new FinancialReconciliationTransitionForm
            { CaseId = item.Id, Version = item.Version });
        Assert.True(approved.Succeeded);
        item = await CurrentCaseAsync(database.Context, item.Id);
        Assert.Equal(FinancialReconciliationCaseStatus.Approved, item.Status);
        Assert.Equal(scenario.Admin2Id, item.ApprovedByUser);
        Assert.NotNull(item.ApprovedDate);
        Assert.Single(await database.Context.FinancialReconciliationEvidence.AsNoTracking().ToListAsync());

        var editApproved = await creator.UpdateDecisionAsync(new FinancialReconciliationDecisionForm
        {
            CaseId = item.Id,
            Version = item.Version,
            IssueType = item.IssueType,
            ProposedDecision = FinancialReconciliationDecision.ConfirmCurrentStateIsCorrect,
            PostingKnowledge = FinancialReconciliationPostingKnowledge.NotApplicable,
            Notes = "Attempt to edit approved case."
        });
        Assert.Equal(FinancialReconciliationCaseOperationStatus.InvalidTransition, editApproved.Status);
        Assert.Equal(before, await FinancialSnapshotAsync(database.Context));
    }

    [Fact]
    public async Task RejectionRequiresReason_FreezesCase_AndPreservesEvidenceWithoutFinancialMutation()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var scenario = await SeedScenarioAsync(database.Context);
        var before = await FinancialSnapshotAsync(database.Context);
        var creator = Service(database.Context, scenario.Admin1Id, scenario.Storage);
        var reviewer = Service(database.Context, scenario.Admin2Id, scenario.Storage);
        var created = await creator.CreateAsync(scenario.SecondReviewPaymentId);
        await CompleteDraftForCurrentStateAsync(database.Context, creator, created.CaseId!.Value);
        var item = await CurrentCaseAsync(database.Context, created.CaseId.Value);

        var missingReason = await reviewer.RejectAsync(new FinancialReconciliationRejectionForm
            { CaseId = item.Id, Version = item.Version, RejectionReason = "" });
        Assert.Equal(FinancialReconciliationCaseOperationStatus.ValidationFailed, missingReason.Status);

        item = await CurrentCaseAsync(database.Context, item.Id);
        var result = await reviewer.RejectAsync(new FinancialReconciliationRejectionForm
        {
            CaseId = item.Id,
            Version = item.Version,
            RejectionReason = "The proposed classification is not supported by the evidence."
        });
        Assert.True(result.Succeeded);
        item = await CurrentCaseAsync(database.Context, item.Id);
        Assert.Equal(FinancialReconciliationCaseStatus.Rejected, item.Status);
        Assert.Equal(scenario.Admin2Id, item.RejectedByUser);
        Assert.Single(await database.Context.FinancialReconciliationEvidence.AsNoTracking()
            .Where(evidence => evidence.ReconciliationCaseId == item.Id).ToListAsync());

        database.Context.ChangeTracker.Clear();
        database.Context.FinancialReconciliationCases.Attach(item);
        item.Notes = "Direct terminal edit";
        await Assert.ThrowsAsync<InvalidOperationException>(() => database.Context.SaveChangesAsync());
        database.Context.ChangeTracker.Clear();
        var evidence = await database.Context.FinancialReconciliationEvidence.AsNoTracking()
            .SingleAsync(record => record.ReconciliationCaseId == item.Id);
        database.Context.FinancialReconciliationEvidence.Attach(evidence);
        evidence.Notes = "Attempt to overwrite historical evidence";
        await Assert.ThrowsAsync<InvalidOperationException>(() => database.Context.SaveChangesAsync());
        database.Context.ChangeTracker.Clear();
        Assert.Equal(before, await FinancialSnapshotAsync(database.Context));
    }

    [Theory]
    [InlineData(StaleMutation.PaymentState)]
    [InlineData(StaleMutation.ChequeStatus)]
    [InlineData(StaleMutation.PaymentAmount)]
    [InlineData(StaleMutation.ChequeAmount)]
    [InlineData(StaleMutation.LinkedCheque)]
    [InlineData(StaleMutation.WorkflowGeneration)]
    [InlineData(StaleMutation.SettlementJournal)]
    public async Task ApprovalBlocksEveryImportantStaleSnapshotChange(StaleMutation mutation)
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var scenario = await SeedScenarioAsync(database.Context);
        var creator = Service(database.Context, scenario.Admin1Id, scenario.Storage);
        var reviewer = Service(database.Context, scenario.Admin2Id, scenario.Storage);
        var created = await creator.CreateAsync(scenario.ReviewPaymentId);
        await CompleteDraftForCurrentStateAsync(database.Context, creator, created.CaseId!.Value);
        var pending = await CurrentCaseAsync(database.Context, created.CaseId.Value);
        await ApplyStaleMutationAsync(database.Context, scenario, mutation);
        database.Context.ChangeTracker.Clear();

        var result = await reviewer.ApproveAsync(new FinancialReconciliationTransitionForm
            { CaseId = pending.Id, Version = pending.Version });

        Assert.Equal(FinancialReconciliationCaseOperationStatus.StaleCase, result.Status);
        Assert.Equal(FinancialReconciliationCaseStatus.PendingApproval,
            (await CurrentCaseAsync(database.Context, pending.Id)).Status);
        if (mutation == StaleMutation.WorkflowGeneration)
            Assert.Contains("Evaluator reason changed", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task StaleVersionAndSecondTerminalTransition_AreRejected()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var scenario = await SeedScenarioAsync(database.Context);
        var creator = Service(database.Context, scenario.Admin1Id, scenario.Storage);
        var reviewer = Service(database.Context, scenario.Admin2Id, scenario.Storage);
        var created = await creator.CreateAsync(scenario.ReviewPaymentId);
        var initial = await CurrentCaseAsync(database.Context, created.CaseId!.Value);
        var form = new FinancialReconciliationDecisionForm
        {
            CaseId = initial.Id,
            Version = initial.Version,
            IssueType = initial.IssueType,
            ProposedDecision = FinancialReconciliationDecision.ConfirmCurrentStateIsCorrect,
            PostingKnowledge = FinancialReconciliationPostingKnowledge.NotApplicable,
            Notes = "The current state is supported by the documented review evidence."
        };
        Assert.True((await creator.UpdateDecisionAsync(form)).Succeeded);
        form.Notes = "A stale administrator tries to overwrite the newer decision.";
        var staleUpdate = await creator.UpdateDecisionAsync(form);
        Assert.Equal(FinancialReconciliationCaseOperationStatus.ConcurrencyConflict, staleUpdate.Status);

        database.Context.ChangeTracker.Clear();
        await CompleteDraftForCurrentStateAsync(database.Context, creator, initial.Id, updateDecision: false);
        var pending = await CurrentCaseAsync(database.Context, initial.Id);
        Assert.True((await reviewer.ApproveAsync(new FinancialReconciliationTransitionForm
            { CaseId = pending.Id, Version = pending.Version })).Succeeded);
        database.Context.ChangeTracker.Clear();
        var secondTransition = await reviewer.RejectAsync(new FinancialReconciliationRejectionForm
        {
            CaseId = pending.Id,
            Version = pending.Version,
            RejectionReason = "A competing stale rejection."
        });
        Assert.Equal(FinancialReconciliationCaseOperationStatus.InvalidTransition, secondTransition.Status);
        Assert.Equal(FinancialReconciliationCaseStatus.Approved,
            (await CurrentCaseAsync(database.Context, pending.Id)).Status);
    }

    [Fact]
    public async Task ConcurrentApproveAndReject_CommitExactlyOneTerminalTransition()
    {
        var databasePath = Path.Combine(
            Path.GetTempPath(),
            $"financial-reconciliation-transition-{Guid.NewGuid():N}.db");
        var options = FileDatabaseOptions(databasePath);
        try
        {
            Scenario scenario;
            int caseId;
            await using (var seedContext = new AppDbContext(
                             options,
                             new TestCurrentUser(TestDataBuilder.AuditUserId, ApplicationRoles.Admin)))
            {
                await seedContext.Database.EnsureCreatedAsync();
                scenario = await SeedScenarioAsync(seedContext);
                var creator = Service(seedContext, scenario.Admin1Id, scenario.Storage);
                var created = await creator.CreateAsync(scenario.ReviewPaymentId);
                caseId = created.CaseId!.Value;
                await CompleteDraftForCurrentStateAsync(seedContext, creator, caseId);
            }

            FinancialReconciliationCase firstCopy;
            FinancialReconciliationCase secondCopy;
            await using var approveContext = new AppDbContext(
                options,
                new TestCurrentUser(scenario.Admin2Id, ApplicationRoles.Admin));
            await using var rejectContext = new AppDbContext(
                options,
                new TestCurrentUser(scenario.Admin2Id, ApplicationRoles.Admin));
            firstCopy = await CurrentCaseAsync(approveContext, caseId);
            secondCopy = await CurrentCaseAsync(rejectContext, caseId);
            var approver = Service(approveContext, scenario.Admin2Id, scenario.Storage);
            var rejecter = Service(rejectContext, scenario.Admin2Id, scenario.Storage);

            var results = await Task.WhenAll(
                approver.ApproveAsync(new FinancialReconciliationTransitionForm
                    { CaseId = caseId, Version = firstCopy.Version }),
                rejecter.RejectAsync(new FinancialReconciliationRejectionForm
                {
                    CaseId = caseId,
                    Version = secondCopy.Version,
                    RejectionReason = "Competing reviewer rejected the proposed decision."
                }));

            Assert.Single(results, result => result.Succeeded);
            Assert.Single(results, result => result.Status is
                FinancialReconciliationCaseOperationStatus.ConcurrencyConflict
                or FinancialReconciliationCaseOperationStatus.InvalidTransition);
            await using var verifyContext = new AppDbContext(options);
            var committed = await CurrentCaseAsync(verifyContext, caseId);
            Assert.True(committed.Status is FinancialReconciliationCaseStatus.Approved
                or FinancialReconciliationCaseStatus.Rejected);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            DeleteSqliteFiles(databasePath);
        }
    }

    [Fact]
    public async Task EvidenceValidationRejectsUnsupportedAndOversizedFiles()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var scenario = await SeedScenarioAsync(database.Context);
        var service = Service(database.Context, scenario.Admin1Id, scenario.Storage);
        var created = await service.CreateAsync(scenario.ReviewPaymentId);
        var item = await CurrentCaseAsync(database.Context, created.CaseId!.Value);

        var unsupported = await service.AddEvidenceAsync(new FinancialReconciliationEvidenceUploadForm
        {
            CaseId = item.Id,
            Version = item.Version,
            EvidenceType = FinancialReconciliationEvidenceType.Other,
            File = File("unsafe.exe", "application/octet-stream", [1, 2, 3])
        });
        var oversized = await service.AddEvidenceAsync(new FinancialReconciliationEvidenceUploadForm
        {
            CaseId = item.Id,
            Version = item.Version,
            EvidenceType = FinancialReconciliationEvidenceType.Other,
            File = File("large.pdf", "application/pdf", new byte[1025])
        });

        Assert.Equal(FinancialReconciliationCaseOperationStatus.ValidationFailed, unsupported.Status);
        Assert.Equal(FinancialReconciliationCaseOperationStatus.ValidationFailed, oversized.Status);
        Assert.Empty(await database.Context.FinancialReconciliationEvidence.ToListAsync());
    }

    [Fact]
    public async Task SubmissionEnforcesPostingKnowledgeAccountAndDecisionSpecificEvidence()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var scenario = await SeedScenarioAsync(database.Context);
        var service = Service(database.Context, scenario.Admin1Id, scenario.Storage);
        var created = await service.CreateAsync(scenario.ReviewPaymentId);
        var item = await CurrentCaseAsync(database.Context, created.CaseId!.Value);

        Assert.True((await service.UpdateDecisionAsync(new FinancialReconciliationDecisionForm
        {
            CaseId = item.Id,
            Version = item.Version,
            IssueType = item.IssueType,
            ProposedDecision = FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted,
            PostingKnowledge = FinancialReconciliationPostingKnowledge.Unknown,
            ProposedBankAccountId = scenario.AccountId,
            ProposedSettlementDate = new DateTime(2026, 3, 5),
            Notes = "Historical posting is still being assessed from bank evidence."
        })).Succeeded);
        item = await CurrentCaseAsync(database.Context, item.Id);
        Assert.True((await service.AddEvidenceAsync(new FinancialReconciliationEvidenceUploadForm
        {
            CaseId = item.Id,
            Version = item.Version,
            EvidenceType = FinancialReconciliationEvidenceType.BankStatement,
            File = Pdf("posting-evidence.pdf")
        })).Succeeded);
        item = await CurrentCaseAsync(database.Context, item.Id);
        var unknownPosting = await service.SubmitAsync(new FinancialReconciliationTransitionForm
            { CaseId = item.Id, Version = item.Version });
        Assert.Equal(FinancialReconciliationCaseOperationStatus.ValidationFailed, unknownPosting.Status);
        Assert.Contains("Posting knowledge", unknownPosting.Error, StringComparison.OrdinalIgnoreCase);

        item = await CurrentCaseAsync(database.Context, item.Id);
        Assert.True((await service.UpdateDecisionAsync(new FinancialReconciliationDecisionForm
        {
            CaseId = item.Id,
            Version = item.Version,
            IssueType = item.IssueType,
            ProposedDecision = FinancialReconciliationDecision.ConfirmClearanceRequiresPosting,
            PostingKnowledge = FinancialReconciliationPostingKnowledge.ConfirmedNotPosted,
            ProposedBankAccountId = null,
            ProposedSettlementDate = new DateTime(2026, 3, 5),
            Notes = "Evidence indicates clearance but no historical posting was performed."
        })).Succeeded);
        item = await CurrentCaseAsync(database.Context, item.Id);
        var missingAccount = await service.SubmitAsync(new FinancialReconciliationTransitionForm
            { CaseId = item.Id, Version = item.Version });
        Assert.Equal(FinancialReconciliationCaseOperationStatus.ValidationFailed, missingAccount.Status);
        Assert.Contains("Bank Account", missingAccount.Error, StringComparison.OrdinalIgnoreCase);

        item = await CurrentCaseAsync(database.Context, item.Id);
        Assert.True((await service.UpdateDecisionAsync(new FinancialReconciliationDecisionForm
        {
            CaseId = item.Id,
            Version = item.Version,
            IssueType = item.IssueType,
            ProposedDecision = FinancialReconciliationDecision.ConfirmClearanceRequiresPosting,
            PostingKnowledge = FinancialReconciliationPostingKnowledge.ConfirmedNotPosted,
            ProposedBankAccountId = scenario.AccountId,
            ProposedSettlementDate = new DateTime(2026, 3, 5),
            Notes = "Evidence indicates clearance but no historical posting was performed."
        })).Succeeded);
        item = await CurrentCaseAsync(database.Context, item.Id);
        Assert.True((await service.SubmitAsync(new FinancialReconciliationTransitionForm
            { CaseId = item.Id, Version = item.Version })).Succeeded);
        Assert.Equal(scenario.AccountBalance, await AccountBalanceAsync(database.Context, scenario.AccountId));
    }

    [Fact]
    public async Task StaleDraftCannotSubmit()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var scenario = await SeedScenarioAsync(database.Context);
        var service = Service(database.Context, scenario.Admin1Id, scenario.Storage);
        var created = await service.CreateAsync(scenario.ReviewPaymentId);
        var item = await CurrentCaseAsync(database.Context, created.CaseId!.Value);
        Assert.True((await service.UpdateDecisionAsync(new FinancialReconciliationDecisionForm
        {
            CaseId = item.Id,
            Version = item.Version,
            IssueType = item.IssueType,
            ProposedDecision = FinancialReconciliationDecision.ConfirmCurrentStateIsCorrect,
            PostingKnowledge = FinancialReconciliationPostingKnowledge.NotApplicable,
            Notes = "The current state was supported before the source data changed."
        })).Succeeded);
        item = await CurrentCaseAsync(database.Context, item.Id);
        await database.Context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE Payment SET Amount = Amount + 1 WHERE Id = {scenario.ReviewPaymentId}");
        database.Context.ChangeTracker.Clear();

        var result = await service.SubmitAsync(new FinancialReconciliationTransitionForm
            { CaseId = item.Id, Version = item.Version });

        Assert.Equal(FinancialReconciliationCaseOperationStatus.StaleCase, result.Status);
        Assert.Equal(FinancialReconciliationCaseStatus.Draft,
            (await CurrentCaseAsync(database.Context, item.Id)).Status);
    }

    [Fact]
    public async Task E1ContinuesUsingEvaluatorTruth_AndShowsCaseLifecycle()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var scenario = await SeedScenarioAsync(database.Context);
        var e1 = new FinancialReconciliationService(
            database.Context,
            new PaymentFinancialCollectionEvaluator(database.Context));
        var creator = Service(database.Context, scenario.Admin1Id, scenario.Storage);
        var reviewer = Service(database.Context, scenario.Admin2Id, scenario.Storage);

        var before = await e1.GetDetailsAsync(scenario.ReviewPaymentId, "Admin");
        Assert.NotNull(before);
        Assert.Null(before!.Case);
        Assert.True(before.CanCreateCase);

        var created = await creator.CreateAsync(scenario.ReviewPaymentId);
        var draft = await e1.GetDetailsAsync(scenario.ReviewPaymentId, "Admin");
        Assert.Equal(created.CaseId, draft!.Case!.Id);
        Assert.Equal(FinancialReconciliationCaseStatus.Draft, draft.Case.Status);
        Assert.False(draft.CanCreateCase);

        await CompleteDraftForCurrentStateAsync(database.Context, creator, created.CaseId!.Value);
        var pending = await CurrentCaseAsync(database.Context, created.CaseId.Value);
        Assert.True((await reviewer.ApproveAsync(new FinancialReconciliationTransitionForm
            { CaseId = pending.Id, Version = pending.Version })).Succeeded);

        var after = await e1.GetIndexAsync(new FinancialReconciliationQuery(), "Admin");
        var row = Assert.Single(after.Records, record => record.PaymentId == scenario.ReviewPaymentId);
        Assert.Equal("Requires Review", row.EvaluatorStatus);
        Assert.Equal(FinancialReconciliationCaseStatus.Approved, row.Case!.Status);
        Assert.Equal("Approved — Awaiting Execution", row.Case.StatusLabel);
    }

    [Theory]
    [InlineData(null, null, HttpStatusCode.Unauthorized)]
    [InlineData("owner-case", ApplicationRoles.Owner, HttpStatusCode.Forbidden)]
    [InlineData("employee-case", ApplicationRoles.Employee, HttpStatusCode.Forbidden)]
    public async Task CaseAndEvidenceRoutes_BlockUnauthorizedUsers(
        string? userId,
        string? role,
        HttpStatusCode expected)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = userId == null
            ? factory.CreateUnauthenticatedClient()
            : factory.CreateAuthenticatedClient(userId, role!);

        Assert.Equal(expected, (await client.GetAsync("/FinancialReconciliation/Cases/1")).StatusCode);
        Assert.Equal(expected, (await client.GetAsync("/FinancialReconciliation/Cases/1/Evidence/1")).StatusCode);
        Assert.Equal(expected, (await client.PostAsync("/FinancialReconciliation/Cases/Create/1", null)).StatusCode);
        Assert.Equal(expected, (await client.PostAsync("/FinancialReconciliation/Cases/1/Approve", null)).StatusCode);
        Assert.Equal(expected, (await client.PostAsync("/FinancialReconciliation/Cases/1/Reject", null)).StatusCode);
    }

    private static FinancialReconciliationCaseService Service(
        AppDbContext context,
        string userId,
        FakeFileStorageService storage) => new(
        context,
        new PaymentFinancialCollectionEvaluator(context),
        new TestCurrentUser(userId, ApplicationRoles.Admin),
        storage,
        Microsoft.Extensions.Options.Options.Create(
            new FileStorageOptions { MaxFileSizeBytes = 1024 }));

    private static async Task CompleteDraftForCurrentStateAsync(
        AppDbContext context,
        FinancialReconciliationCaseService service,
        int caseId,
        bool updateDecision = true)
    {
        var item = await CurrentCaseAsync(context, caseId);
        if (updateDecision)
        {
            Assert.True((await service.UpdateDecisionAsync(new FinancialReconciliationDecisionForm
            {
                CaseId = item.Id,
                Version = item.Version,
                IssueType = item.IssueType,
                ProposedDecision = FinancialReconciliationDecision.ConfirmCurrentStateIsCorrect,
                PostingKnowledge = FinancialReconciliationPostingKnowledge.NotApplicable,
                Notes = "The current state is supported by a complete administrative review."
            })).Succeeded);
        }
        item = await CurrentCaseAsync(context, caseId);
        Assert.True((await service.AddEvidenceAsync(new FinancialReconciliationEvidenceUploadForm
        {
            CaseId = item.Id,
            Version = item.Version,
            EvidenceType = FinancialReconciliationEvidenceType.AccountantConfirmation,
            File = Pdf($"case-{caseId}-confirmation.pdf"),
            Notes = "Accountant confirmation retained for review."
        })).Succeeded);
        item = await CurrentCaseAsync(context, caseId);
        Assert.True((await service.SubmitAsync(new FinancialReconciliationTransitionForm
            { CaseId = item.Id, Version = item.Version })).Succeeded);
    }

    private static async Task ApplyStaleMutationAsync(
        AppDbContext context,
        Scenario scenario,
        StaleMutation mutation)
    {
        switch (mutation)
        {
            case StaleMutation.PaymentState:
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Payment SET State = 1 WHERE Id = {scenario.ReviewPaymentId}");
                break;
            case StaleMutation.ChequeStatus:
                var sentDate = new DateTime(2026, 3, 1);
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Cheque SET Status = 1, DateInsideAccount = {sentDate}, BankAccountsId = {scenario.AccountId}, ChequeBankBatchId = {scenario.BatchId} WHERE Id = {scenario.ReviewChequeId}");
                break;
            case StaleMutation.PaymentAmount:
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Payment SET Amount = Amount + 1 WHERE Id = {scenario.ReviewPaymentId}");
                break;
            case StaleMutation.ChequeAmount:
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Cheque SET Amount = Amount + 1 WHERE Id = {scenario.ReviewChequeId}");
                break;
            case StaleMutation.LinkedCheque:
                var replacement = Cheque("STALE-REPLACEMENT", 700m, ChequeStatus.Received);
                context.Cheques.Add(replacement);
                await context.SaveChangesAsync();
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Payment SET ChqeueId = {replacement.Id} WHERE Id = {scenario.ReviewPaymentId}");
                break;
            case StaleMutation.WorkflowGeneration:
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Payment SET WorkflowGeneration = 2 WHERE Id = {scenario.ReviewPaymentId}");
                break;
            case StaleMutation.SettlementJournal:
                context.ChequeSettlementJournals.Add(TestDataBuilder.Audit(new ChequeSettlementJournal
                {
                    PaymentId = scenario.ReviewPaymentId,
                    ChequeId = scenario.ReviewChequeId,
                    BankAccountId = scenario.AccountId,
                    Amount = 700m,
                    SettlementType = ChequeSettlementType.Clearance,
                    SettlementDate = new DateTime(2026, 3, 5)
                }));
                await context.SaveChangesAsync();
                break;
        }
    }

    private static async Task<Scenario> SeedScenarioAsync(AppDbContext context)
    {
        await TestDataBuilder.SeedAuditUserAsync(context);
        const string admin1 = "reconciliation-admin-1";
        const string admin2 = "reconciliation-admin-2";
        context.Users.AddRange(
            TestDataBuilder.User(admin1, "reconciliation-admin-1@example.test"),
            TestDataBuilder.User(admin2, "reconciliation-admin-2@example.test"));
        var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Case Owner");
        var project = TestDataBuilder.Project("Case Project");
        var tenant = TestDataBuilder.Tenant("case");
        var deposit = TestDataBuilder.Deposit();
        context.AddRange(owner, project, tenant, deposit);
        await context.SaveChangesAsync();
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Case Account",
            AccountValue = 15_000m,
        });
        context.BankAccounts.Add(account);
        await context.SaveChangesAsync();
        project.BankAccountsId = account.Id;
        var unit = TestDataBuilder.Unit(project.Id, "CASE-1");
        context.Units.Add(unit);
        await context.SaveChangesAsync();
        var contract = TestDataBuilder.Contract(unit.Id, tenant.Id, deposit.Id,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
        context.Contracts.Add(contract);
        var batch = TestDataBuilder.Audit(new ChequeBankBatch
        {
            BatchNumber = "CASE-BATCH-1",
            SubmissionDate = new DateTime(2026, 3, 1),
            BankAccountsId = account.Id,
            Notes = string.Empty,
            BankReceiptReference = string.Empty,
            BankReceiptAttachment = string.Empty
        });
        context.ChequeBankBatches.Add(batch);
        await context.SaveChangesAsync();

        var review = Payment(contract.Id, 700m, TypeOfPayment.Cheque, State.ClearPayment, null,
            Cheque("CASE-REVIEW", 700m, ChequeStatus.Received));
        var secondReview = Payment(contract.Id, 710m, TypeOfPayment.Cheque, State.ClearPayment, null,
            Cheque("CASE-REVIEW-2", 710m, ChequeStatus.Received));
        var collected = Payment(contract.Id, 100m, TypeOfPayment.Cash, State.ClearPayment,
            PaymentWorkflowGeneration.V2);
        collected.Cash = TestDataBuilder.Audit(new Cash
        {
            Amount = 100m,
            ReceivedDate = new DateTime(2026, 2, 1),
            BankStateAtt = string.Empty,
            DepositRecAtt = string.Empty
        });
        var outstanding = Payment(contract.Id, 200m, TypeOfPayment.Cash, State.PendingPayment,
            PaymentWorkflowGeneration.V2);
        var awaiting = Payment(contract.Id, 300m, TypeOfPayment.Cheque, State.PendingPayment,
            PaymentWorkflowGeneration.V2, Cheque("CASE-AWAIT", 300m, ChequeStatus.Received));
        var returned = Payment(contract.Id, 400m, TypeOfPayment.Cheque, State.BouncePayment,
            PaymentWorkflowGeneration.V2,
            Cheque("CASE-RETURN", 400m, ChequeStatus.Returned, account.Id, batch,
                returnedDate: new DateTime(2026, 3, 5), returnReason: "Returned by bank"));
        context.Payments.AddRange(review, secondReview, collected, outstanding, awaiting, returned);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        return new Scenario(
            admin1,
            admin2,
            account.Id,
            account.AccountValue,
            batch.Id,
            review.Id,
            review.ChqeueId!.Value,
            secondReview.Id,
            collected.Id,
            outstanding.Id,
            awaiting.Id,
            returned.Id,
            new FakeFileStorageService());
    }

    private static PaymentEntity Payment(
        int contractId,
        decimal amount,
        TypeOfPayment method,
        State state,
        PaymentWorkflowGeneration? workflow,
        Cheque? cheque = null) => TestDataBuilder.Audit(new PaymentEntity
    {
        ContractId = contractId,
        Amount = amount,
        Date = new DateTime(2026, 6, 1),
        ObligationPeriodStart = new DateTime(2026, 6, 1),
        ObligationPeriodEnd = new DateTime(2026, 6, 30),
        Type = PaymentType.RentPayment,
        TypeOfPayment = method,
        State = state,
        WorkflowGeneration = workflow,
        Chqeue = cheque!,
        Notes = string.Empty
    });

    private static Cheque Cheque(
        string number,
        decimal amount,
        ChequeStatus status,
        int? accountId = null,
        ChequeBankBatch? batch = null,
        DateTime? returnedDate = null,
        string returnReason = "") => TestDataBuilder.Audit(new Cheque
    {
        ChequeNo = number,
        BankName = "Case Bank",
        Amount = amount,
        ReceivedDate = new DateTime(2026, 2, 1),
        Status = status,
        DateInsideAccount = status == ChequeStatus.Received ? null : batch?.SubmissionDate,
        ReturnedDate = returnedDate,
        ReturnReason = returnReason,
        BankAccountsId = accountId,
        BankBatch = batch,
        CopyAtt = string.Empty,
        DateOfCollectAtt = string.Empty,
        BankStateAtt = string.Empty
    });

    private static FormFile Pdf(string name) => File(name, "application/pdf", "%PDF-test"u8.ToArray());

    private static FormFile File(string name, string contentType, byte[] content)
    {
        var stream = new MemoryStream(content);
        return new FormFile(stream, 0, content.Length, "file", name)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
    }

    private static Task<FinancialReconciliationCase> CurrentCaseAsync(AppDbContext context, int id) =>
        context.FinancialReconciliationCases.AsNoTracking().SingleAsync(item => item.Id == id);

    private static Task<decimal> AccountBalanceAsync(AppDbContext context, int id) =>
        context.BankAccounts.AsNoTracking().Where(item => item.Id == id).Select(item => item.AccountValue).SingleAsync();

    private static async Task<string> FinancialSnapshotAsync(AppDbContext context)
    {
        var payments = await context.Payments.AsNoTracking().OrderBy(item => item.Id)
            .Select(item => $"P:{item.Id}:{item.State}:{item.Amount}:{item.ChqeueId}:{item.WorkflowGeneration}:{item.Version}:{item.UpdatedDate}").ToListAsync();
        var cheques = await context.Cheques.AsNoTracking().OrderBy(item => item.Id)
            .Select(item => $"C:{item.Id}:{item.Status}:{item.Amount}:{item.BankAccountsId}:{item.ChequeBankBatchId}:{item.Version}:{item.UpdatedDate}").ToListAsync();
        var accounts = await context.BankAccounts.AsNoTracking().OrderBy(item => item.Id)
            .Select(item => $"A:{item.Id}:{item.AccountValue}:{item.Version}:{item.UpdatedDate}").ToListAsync();
        var journals = await context.ChequeSettlementJournals.AsNoTracking().OrderBy(item => item.Id)
            .Select(item => $"J:{item.Id}:{item.PaymentId}:{item.ChequeId}:{item.Amount}:{item.Version}").ToListAsync();
        return string.Join('|', payments.Concat(cheques).Concat(accounts).Concat(journals));
    }

    private static DbContextOptions<AppDbContext> FileDatabaseOptions(string path) =>
        new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={path};Foreign Keys=True;Default Timeout=10")
            .Options;

    private static void DeleteSqliteFiles(string path)
    {
        foreach (var file in new[] { path, $"{path}-shm", $"{path}-wal" })
        {
            if (System.IO.File.Exists(file)) System.IO.File.Delete(file);
        }
    }

    public enum StaleMutation
    {
        PaymentState,
        ChequeStatus,
        PaymentAmount,
        ChequeAmount,
        LinkedCheque,
        WorkflowGeneration,
        SettlementJournal
    }

    private sealed record Scenario(
        string Admin1Id,
        string Admin2Id,
        int AccountId,
        decimal AccountBalance,
        int BatchId,
        int ReviewPaymentId,
        int ReviewChequeId,
        int SecondReviewPaymentId,
        int CollectedPaymentId,
        int OutstandingPaymentId,
        int AwaitingPaymentId,
        int ReturnedPaymentId,
        FakeFileStorageService Storage);

    private sealed class TestCurrentUser(string id, string role) : ICurrentUser
    {
        public string UserId => id;
        public string UserName => id;
        public bool IsAuthenticated => true;
        public bool IsInRole(string value) => value == role;
    }
}
