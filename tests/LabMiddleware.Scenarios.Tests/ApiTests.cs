using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using LabMiddleware.Application.Editing;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Protocols;
using LabMiddleware.Host.Api;
using LabMiddleware.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Scenarios.Tests;

/// <summary>
/// La API de H10a contra el Host real y la base de prueba (doc 11, H10a): cada endpoint, el 409 por edición vieja, el
/// formato de los valores en las dos culturas y el puesto en la auditoría.
/// </summary>
[TestFixture]
[Category(TestDatabase.Category)]
public class ApiTests
{
    private const string Lezano = "167541";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private ApiTestHost _api = null!;
    private HttpClient _client = null!;
    private PipelineTestHost _pipeline = null!;

    [OneTimeSetUp]
    public void StartApi()
    {
        _api = new ApiTestHost();
        _client = _api.CreateClient();
    }

    [OneTimeTearDown]
    public async Task StopApiAsync()
    {
        _client.Dispose();
        await _api.DisposeAsync();
    }

    [SetUp]
    public async Task StartPipelineAsync()
    {
        _pipeline = await PipelineTestHost.StartAsync();
    }

    [TearDown]
    public async Task StopPipelineAsync()
    {
        await _pipeline.DisposeAsync();
    }

    [Test]
    public async Task Status_CountsTheTrayAndTheLastMessage()
    {
        await SendRoutineWithPdfAsync();
        await _pipeline.SendAsync(TestPaths.ReadMock("03_167541_dilucion.bin"), 1);
        await _pipeline.SendAsync(TestPaths.ReadMock("06_apellido_no_coincide.bin"), 1);
        await _pipeline.CrossAsync();

        StatusDto status = (await GetAsync<StatusDto>("/api/status"))!;

        Assert.That(status.ReviewCount, Is.EqualTo(2), "El duplicado de la urea y el apellido que no coincide.");
        Assert.That(status.UnassignedCount, Is.Zero);
        Assert.That(status.WaitingCount, Is.Zero);
        Assert.That(status.LastMessageAt, Is.Not.Null);
    }

    [Test]
    public async Task Protocols_ListShowsProgressAndFilters()
    {
        await SendRoutineWithPdfAsync();

        List<ProtocolSummaryDto> all = (await GetAsync<List<ProtocolSummaryDto>>("/api/protocols"))!;
        List<ProtocolSummaryDto> pending = (await GetAsync<List<ProtocolSummaryDto>>("/api/protocols?filter=Pending"))!;

        ProtocolSummaryDto lezano = all.Single();
        Assert.That(lezano.Number, Is.EqualTo(Lezano));
        Assert.That(lezano.PatientName, Is.EqualTo("LEZANO ARTURO OSCAR"));
        Assert.That((lezano.Received, lezano.Requested, lezano.Status), Is.EqualTo((12, 12, ProtocolStatus.Complete)));
        Assert.That(pending, Is.Empty);
    }

    [TestCase("es-AR")]
    [TestCase("")]
    public async Task ProtocolDetail_ValuesAreTextWithCommaAndTheMappingDecimals(string culture)
    {
        // D21, R25, K28: el mismo texto con cualquier cultura del servidor.
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        await SendRoutineWithPdfAsync();

        ProtocolDetailDto detail = (await GetAsync<ProtocolDetailDto>($"/api/protocols/{Lezano}"))!;

        Assert.That(ResultOf(detail, "412").Value, Is.EqualTo("0,90"), "GLU con 2 decimales.");
        Assert.That(ResultOf(detail, "873").Value, Is.EqualTo("37"), "GOT sin decimales.");
        Assert.That(ResultOf(detail, "412").TransmittedValue, Is.EqualTo("0.900000"));
    }

    [Test]
    public async Task ProtocolDetail_OfAnUnknownNumber_IsNotFound()
    {
        HttpResponseMessage response = await _client.GetAsync("/api/protocols/999999");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Factor_IsAppliedAndShownWithTheMarkAndTheWarning()
    {
        await SendRoutineWithPdfAsync();

        HttpResponseMessage response = await PostAsync("/api/results/factor", new FactorRequest([new ValueEdit(1, 0)], "2", null));

        ActionResponse action = (await response.Content.ReadFromJsonAsync<ActionResponse>(Json))!;
        ResultDto glucose = ResultOf((await GetAsync<ProtocolDetailDto>($"/api/protocols/{Lezano}"))!, "412");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(action.Warnings, Is.EqualTo(new[] { ResultValueEditor.AutomaticDilutionWarning }));
        Assert.That((glucose.Value, glucose.OriginalValue, glucose.HasMark, glucose.ValueVersion), Is.EqualTo(("1,80", "0,90", true, 1)));
        Assert.That(glucose.DilutionFactor, Is.EqualTo("2"));
    }

    [Test]
    public async Task EditWithAnOldVersion_Returns409WithProblemDetails()
    {
        await SendRoutineWithPdfAsync();
        await PostAsync("/api/results/1/correction", new CorrectionRequest(0, "1,1", null));

        HttpResponseMessage response = await PostAsync("/api/results/1/doubtful", new DoubtfulRequest(0, true, null));

        ProblemDetails problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>(Json))!;
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(problem.Detail, Is.EqualTo(ResultValueEditor.ConflictMessage));
    }

    [TestCase("abc")]
    [TestCase("1")]
    public async Task InvalidFactor_Returns400(string factor)
    {
        await SendRoutineWithPdfAsync();

        HttpResponseMessage response = await PostAsync("/api/results/factor", new FactorRequest([new ValueEdit(1, 0)], factor, null));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Actions_RecordTheStationInTheAudit()
    {
        await SendRoutineWithPdfAsync();

        await PostAsync("/api/results/1/doubtful", new DoubtfulRequest(0, true, "Hemolizada"));

        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        Assert.That(await db.AuditEvents.Select(e => e.Workstation).SingleAsync(), Is.EqualTo(ApiTestHost.StationAddress.ToString()));
        Assert.That(await db.ResultValueVersions.Select(v => v.Workstation).SingleAsync(), Is.EqualTo(ApiTestHost.StationAddress.ToString()));
    }

    [Test]
    public async Task ChooseInADuplicate_MarksTheChosenResult()
    {
        await SendRoutineWithPdfAsync();
        await _pipeline.SendAsync(TestPaths.ReadMock("03_167541_dilucion.bin"), 1);
        await _pipeline.CrossAsync();
        DeterminationDto urea = DeterminationOf((await GetAsync<ProtocolDetailDto>($"/api/protocols/{Lezano}"))!, "902");

        HttpResponseMessage response = await PostAsync($"/api/determinations/{urea.Id}/choose", new ChooseRequest(urea.Version, 2, null, null));

        DeterminationDto after = DeterminationOf((await GetAsync<ProtocolDetailDto>($"/api/protocols/{Lezano}"))!, "902");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(after.State, Is.EqualTo(DeterminationState.Received));
        Assert.That(after.Results.Single(r => r.IsChosen).Id, Is.EqualTo(2));
        Assert.That(after.Results.Single(r => r.IsChosen).HasMark, Is.True);
    }

    [Test]
    public async Task Tray_UnassignedHasTheSuggestionsAndAssigningEmptiesIt()
    {
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        byte[] urea = MessageEditor.WithField(ScenarioMessages.RoutineMockMessages()[ScenarioMessages.UreaMessageIndex], "PID", 5, "167542 LEZANO");
        await _pipeline.SendAsync(urea, 1);
        _pipeline.Clock.Advance(TimeSpan.FromHours(2));
        await _pipeline.CrossAsync();

        CaseDto notFound = (await GetAsync<List<CaseDto>>("/api/cases?tab=Unassigned"))!.Single();
        HttpResponseMessage response = await PostAsync("/api/results/1/assign", new AssignRequest(null, Lezano));

        Assert.That(notFound.Type, Is.EqualTo(ReviewCaseType.ProtocolNotFound));
        Assert.That(notFound.Results.Single().Value, Is.EqualTo("1,23"));
        Assert.That(notFound.Proposal?.Suggestions?[0].Number, Is.EqualTo(Lezano));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await GetAsync<List<CaseDto>>("/api/cases?tab=Unassigned"), Is.Empty);
    }

    [Test]
    public async Task Tray_ReviewCaseCanBeAcceptedAndDiscardedOnesDisappear()
    {
        await SendRoutineWithPdfAsync();
        await _pipeline.Values.ApplyFactorAsync([new ValueEdit(7, 0)], 2m, null, OperatorContext.Anonymous, CancellationToken.None);
        CaseDto operand = (await GetAsync<List<CaseDto>>("/api/cases?tab=Review"))!.Single();

        HttpResponseMessage accepted = await PostAsync($"/api/cases/{operand.Id}/accept", new AcceptRequest(operand.Version, null));
        HttpResponseMessage again = await PostAsync($"/api/cases/{operand.Id}/accept", new AcceptRequest(operand.Version, null));

        Assert.That(operand.Type, Is.EqualTo(ReviewCaseType.OperandModified));
        Assert.That(operand.ProtocolNumber, Is.EqualTo(Lezano));
        Assert.That(accepted.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task WaitingResults_AreTheOnesWithoutProtocol()
    {
        await _pipeline.SendAsync(ScenarioMessages.RoutineMock(), ScenarioMessages.RoutineMessageCount);
        await _pipeline.CrossAsync();

        List<ResultDto> waiting = (await GetAsync<List<ResultDto>>("/api/waiting-results"))!;

        Assert.That(waiting, Has.Count.EqualTo(12));
        Assert.That(waiting[0].Identification, Is.EqualTo("167541 LEZANO"));
    }

    [Test]
    public async Task Samples_AndControls_AreListed()
    {
        await SendRoutineWithPdfAsync();
        await _pipeline.SendAsync(BaseDocumentMessages.ControlMessage, 1);

        List<SampleDto> samples = (await GetAsync<List<SampleDto>>("/api/samples"))!;
        List<ControlDto> controls = (await GetAsync<List<ControlDto>>("/api/controls"))!;

        Assert.That(samples.Single().Results, Has.Count.EqualTo(12));
        Assert.That(samples.Single().Results.All(r => r.AssignedProtocolNumber == Lezano), Is.True);
        Assert.That(controls, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task AssignSample_ReportsEachResult()
    {
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        List<byte[]> messages = ScenarioMessages.RoutineMockMessages()
            .Select(message => MessageEditor.WithField(message, "PID", 5, "LEZANO 167541"))
            .ToList();
        await _pipeline.SendMessagesAsync(messages);
        await _pipeline.CrossAsync();
        long sampleId = (await GetAsync<List<SampleDto>>("/api/samples"))!.Single().Id;

        HttpResponseMessage response = await PostAsync($"/api/samples/{sampleId}/assign", new AssignSampleRequest(Lezano));

        AssignSampleResponse body = (await response.Content.ReadFromJsonAsync<AssignSampleResponse>(Json))!;
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(body.Lines.Count(line => line.Result == SampleAssignmentResult.Assigned), Is.EqualTo(12));
    }

    [Test]
    public async Task Config_ShowsTheMappingAndUpdatesItWithAudit()
    {
        ConfigDto config = (await GetAsync<ConfigDto>("/api/config"))!;

        HttpResponseMessage updated = await PutAsync("/api/config/mapping/9021", new MappingUpdateRequest(false, 2));
        HttpResponseMessage tooMany = await PutAsync("/api/config/mapping/9021", new MappingUpdateRequest(false, 9));

        ConfigDto after = (await GetAsync<ConfigDto>("/api/config"))!;
        try
        {
            Assert.That(config.Mappings, Has.Count.EqualTo(46));
            Assert.That(config.Mappings.Single(m => m.TestCode == "412").Decimals, Is.EqualTo(2));
            Assert.That(config.Practices, Is.Not.Empty);
            Assert.That(updated.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(tooMany.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(after.Mappings.Single(m => m.TestCode == "9021").IsActive, Is.False);
            Assert.That(await PipelineTestHost.AuditActionsAsync(), Is.EqualTo(new[] { "UpdateMapping" }));
        }
        finally
        {
            MappingDto original = config.Mappings.Single(m => m.TestCode == "9021");
            await PutAsync("/api/config/mapping/9021", new MappingUpdateRequest(original.IsActive, original.Decimals));
        }
    }

    [Test]
    public async Task ManualProtocol_CreateAndEditWithItsVersion()
    {
        var patient = new LabMiddleware.Application.Orders.OrderPatient("PEREZ JUAN", "40", "GARCIA BEATRIZ", "OSDE");
        HttpResponseMessage created = await PostAsync(
            "/api/protocols", new CreateProtocolRequest("167700", ExampleProtocols.Today, patient, [new PracticeRequest("412", "GLUCOSA")]));
        ProtocolDetailDto protocol = (await GetAsync<ProtocolDetailDto>("/api/protocols/167700"))!;

        HttpResponseMessage edited = await PutAsync($"/api/protocols/{protocol.Id}", new EditProtocolRequest(protocol.Version, "167701", null));
        HttpResponseMessage stale = await PutAsync($"/api/protocols/{protocol.Id}", new EditProtocolRequest(protocol.Version, "167702", null));

        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(edited.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(stale.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That((await GetAsync<ProtocolDetailDto>("/api/protocols/167701"))!.OriginalNumber, Is.EqualTo("167700"));
    }

    [Test]
    public async Task History_ShowsTheFormattedVersions()
    {
        await SendRoutineWithPdfAsync();
        await PostAsync("/api/results/factor", new FactorRequest([new ValueEdit(1, 0)], "2,5", null));

        List<HistoryEntryDto> history = (await GetAsync<List<HistoryEntryDto>>("/api/results/1/history"))!;

        Assert.That(history.Single().Value, Is.EqualTo("2,25"));
        Assert.That(history.Single().DilutionFactor, Is.EqualTo("2,5"));
    }

    [Test]
    public async Task Sheet_PrintingTwice_GivesVersions1And2_AndAnEditShowsItChanged()
    {
        // H11, doc 07 §3.2: versión por impresión y aviso de "cambió desde la impresión".
        await SendRoutineWithPdfAsync();

        SheetDto first = (await (await PostAsync($"/api/protocols/{Lezano}/prints", new { })).Content.ReadFromJsonAsync<SheetDto>(Json))!;
        SheetDto second = (await (await PostAsync($"/api/protocols/{Lezano}/prints", new { })).Content.ReadFromJsonAsync<SheetDto>(Json))!;
        await PostAsync("/api/results/factor", new FactorRequest([new ValueEdit(1, 0)], "2", null));
        SheetDto preview = (await GetAsync<SheetDto>($"/api/protocols/{Lezano}/sheet"))!;
        ProtocolSummaryDto summary = (await GetAsync<List<ProtocolSummaryDto>>("/api/protocols"))!.Single();

        Assert.That((first.Version, second.Version, preview.Version), Is.EqualTo((1, 2, (int?)null)));
        Assert.That(first.ChangedSincePrint, Is.False);
        Assert.That(preview.Lines.Single(line => line.Value == "*1,80").Unit, Is.Not.Empty, "La glucosa con factor lleva la marca única (D9).");
        Assert.That(preview.ChangedSincePrint, Is.True);
        Assert.That(summary.LastPrintedAt, Is.Not.Null);
        Assert.That(summary.ChangedSincePrint, Is.True);
    }

    private async Task SendRoutineWithPdfAsync()
    {
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        await _pipeline.SendAsync(ScenarioMessages.RoutineMock(), ScenarioMessages.RoutineMessageCount);
        await _pipeline.CrossAsync();
    }

    private async Task<T?> GetAsync<T>(string url)
    {
        HttpResponseMessage response = await _client.GetAsync(url);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), url);
        return await response.Content.ReadFromJsonAsync<T>(Json);
    }

    private Task<HttpResponseMessage> PostAsync<T>(string url, T body)
    {
        return _client.PostAsJsonAsync(url, body, Json);
    }

    private Task<HttpResponseMessage> PutAsync<T>(string url, T body)
    {
        return _client.PutAsJsonAsync(url, body, Json);
    }

    private static DeterminationDto DeterminationOf(ProtocolDetailDto detail, string practiceCode)
    {
        return detail.Determinations.Single(d => d.PracticeCode == practiceCode && d.PanelItem is null);
    }

    private static ResultDto ResultOf(ProtocolDetailDto detail, string testCode)
    {
        return detail.Determinations.SelectMany(d => d.Results).Single(r => r.TestCode == testCode);
    }
}
