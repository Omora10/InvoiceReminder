using InvoiceReminder.Application.Abstractions;
using InvoiceReminder.Application.Models;
using InvoiceReminder.Application.Reminders;
using InvoiceReminder.Domain;
using Moq;

namespace InvoiceReminder.Tests;

public sealed class ReminderProcessorTests
{
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);

    private readonly Mock<IInvoiceRepository> _invoices = new();
    private readonly Mock<IReminderHistoryRepository> _history = new();
    private readonly Mock<IEmailSender> _email = new();
    private readonly Mock<IReminderProcessorLog> _log = new();
    private readonly List<ReminderHistoryEntry> _entries = [];

    public ReminderProcessorTests()
    {
        _history.Setup(h => h.AddEntryAsync(It.IsAny<ReminderHistoryEntry>(), It.IsAny<CancellationToken>()))
            .Callback<ReminderHistoryEntry, CancellationToken>((entry, _) => _entries.Add(entry))
            .Returns(Task.CompletedTask);
        _invoices.Setup(r => r.TryAcquireLeaseAsync(It.IsAny<string>(), It.IsAny<InvoiceStatus>(), It.IsAny<string>(), Lease, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _invoices.Setup(r => r.TryTransitionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<InvoiceStatus>(), It.IsAny<InvoiceStatus>(), It.IsAny<LastReminder>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _email.Setup(e => e.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(EmailSendResult.Success());
    }

    private ReminderProcessor CreateProcessor() =>
        new(_invoices.Object, _history.Object, _email.Object, TimeProvider.System, Lease, _log.Object);

    private void GivenCandidates(params Invoice[] invoices) =>
        _invoices.Setup(r => r.GetReminderCandidatesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(invoices);

    private static Invoice NewInvoice(string id, InvoiceStatus status, string email = "cliente@example.com") => new()
    {
        Id = id,
        CustomerId = "cli-1",
        CustomerName = "Cliente Uno",
        CustomerEmail = email,
        InvoiceNumber = $"FAC-{id}",
        Amount = 1000m,
        Currency = "COP",
        DueDate = DateTime.UtcNow.AddDays(-5),
        Status = status,
        CreatedAt = DateTime.UtcNow.AddDays(-30),
    };

    [Fact]
    public async Task First_reminder_sends_second_notice_and_moves_to_second_reminder()
    {
        GivenCandidates(NewInvoice("1", InvoiceStatus.FirstReminder));

        var run = await CreateProcessor().RunAsync(CancellationToken.None);

        _email.Verify(e => e.SendAsync(It.Is<EmailMessage>(m => m.Subject.StartsWith("Segundo recordatorio")), It.IsAny<CancellationToken>()), Times.Once);
        _invoices.Verify(r => r.TryTransitionAsync("1", run.Id, InvoiceStatus.FirstReminder, InvoiceStatus.SecondReminder,
            It.Is<LastReminder>(l => l.Type == ReminderType.SecondReminderNotice && l.FromStatus == InvoiceStatus.FirstReminder),
            It.IsAny<CancellationToken>()), Times.Once);
        var entry = Assert.Single(_entries);
        Assert.Equal(ReminderOutcome.Sent, entry.Outcome);
        Assert.Equal(InvoiceStatus.SecondReminder, entry.NewStatus);
        Assert.Equal(new ProcessingSummary(1, 1, 0, 0, 0, 0), run.Summary);
        Assert.NotNull(run.FinishedAt);
    }

    [Fact]
    public async Task Second_reminder_sends_deactivation_notice_and_deactivates()
    {
        GivenCandidates(NewInvoice("2", InvoiceStatus.SecondReminder));

        await CreateProcessor().RunAsync(CancellationToken.None);

        _email.Verify(e => e.SendAsync(It.Is<EmailMessage>(m => m.Subject.StartsWith("Aviso de desactivación")), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(InvoiceStatus.Deactivated, Assert.Single(_entries).NewStatus);
    }

    [Fact]
    public async Task Lease_not_acquired_is_conflict_without_email()
    {
        GivenCandidates(NewInvoice("1", InvoiceStatus.FirstReminder));
        _invoices.Setup(r => r.TryAcquireLeaseAsync("1", It.IsAny<InvoiceStatus>(), It.IsAny<string>(), Lease, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var run = await CreateProcessor().RunAsync(CancellationToken.None);

        _email.Verify(e => e.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Equal(ReminderOutcome.Conflict, Assert.Single(_entries).Outcome);
        Assert.Equal(1, run.Summary.Conflicts);
    }

    [Fact]
    public async Task Email_failure_keeps_status_and_releases_lease()
    {
        GivenCandidates(NewInvoice("1", InvoiceStatus.FirstReminder));
        _email.Setup(e => e.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(EmailSendResult.Failure("SMTP caído"));

        var run = await CreateProcessor().RunAsync(CancellationToken.None);

        _invoices.Verify(r => r.TryTransitionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<InvoiceStatus>(), It.IsAny<InvoiceStatus>(), It.IsAny<LastReminder>(), It.IsAny<CancellationToken>()), Times.Never);
        _invoices.Verify(r => r.ReleaseLeaseAsync("1", run.Id, It.IsAny<CancellationToken>()), Times.Once);
        var entry = Assert.Single(_entries);
        Assert.Equal(ReminderOutcome.EmailFailed, entry.Outcome);
        Assert.Null(entry.NewStatus);
        Assert.Equal("SMTP caído", entry.ErrorMessage);
    }

    [Fact]
    public async Task Transition_rejected_after_send_is_conflict()
    {
        GivenCandidates(NewInvoice("1", InvoiceStatus.FirstReminder));
        _invoices.Setup(r => r.TryTransitionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<InvoiceStatus>(), It.IsAny<InvoiceStatus>(), It.IsAny<LastReminder>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        await CreateProcessor().RunAsync(CancellationToken.None);

        Assert.Equal(ReminderOutcome.Conflict, Assert.Single(_entries).Outcome);
    }

    [Fact]
    public async Task Transition_exception_after_send_is_sent_but_not_updated()
    {
        GivenCandidates(NewInvoice("1", InvoiceStatus.FirstReminder));
        _invoices.Setup(r => r.TryTransitionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<InvoiceStatus>(), It.IsAny<InvoiceStatus>(), It.IsAny<LastReminder>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException());

        var run = await CreateProcessor().RunAsync(CancellationToken.None);

        Assert.Equal(ReminderOutcome.SentButNotUpdated, Assert.Single(_entries).Outcome);
        Assert.Equal(1, run.Summary.SentButNotUpdated);
    }

    [Fact]
    public async Task Failure_in_one_invoice_does_not_stop_the_others()
    {
        GivenCandidates(NewInvoice("1", InvoiceStatus.FirstReminder), NewInvoice("2", InvoiceStatus.SecondReminder));
        _invoices.Setup(r => r.TryAcquireLeaseAsync("1", It.IsAny<InvoiceStatus>(), It.IsAny<string>(), Lease, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));

        var run = await CreateProcessor().RunAsync(CancellationToken.None);

        Assert.Equal([ReminderOutcome.Error, ReminderOutcome.Sent], _entries.Select(e => e.Outcome));
        Assert.Equal(new ProcessingSummary(2, 1, 0, 0, 0, 1), run.Summary);
        Assert.DoesNotContain("boom", _entries[0].ErrorMessage);
    }

    [Fact]
    public async Task Run_is_created_and_completed_with_summary()
    {
        GivenCandidates();

        var run = await CreateProcessor().RunAsync(CancellationToken.None);

        _history.Verify(h => h.CreateRunAsync(It.Is<ProcessingRun>(r => r.Id == run.Id && r.FinishedAt == null), It.IsAny<CancellationToken>()), Times.Once);
        _history.Verify(h => h.CompleteRunAsync(run.Id, run.FinishedAt!.Value, ProcessingSummary.Empty, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Composed_email_encodes_customer_data_in_html()
    {
        var invoice = NewInvoice("1", InvoiceStatus.FirstReminder) with { CustomerName = "<script>x</script>" };

        var message = ReminderEmailComposer.Compose(invoice, ReminderType.SecondReminderNotice);

        Assert.DoesNotContain("<script>", message.HtmlBody);
        Assert.Contains("&lt;script&gt;", message.HtmlBody);
        Assert.Equal("cliente@example.com", message.ToAddress);
    }
}
