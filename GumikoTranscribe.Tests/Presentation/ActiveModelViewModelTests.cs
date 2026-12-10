using NSubstitute;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Presentation.Models;

namespace GumikoTranscribe.Tests.Presentation;

public class ActiveModelViewModelTests
{
    private readonly IModelsController _models = Substitute.For<IModelsController>();
    private readonly IDictationController _dictation = Substitute.For<IDictationController>();

    [Fact]
    public async Task Shows_Active_Model()
    {
        var viewModel = await LoadAsync(State("tiny", ModelStatus.Downloaded), State("base", ModelStatus.Active));

        Assert.Equal("base", viewModel.Text);
    }

    [Fact]
    public async Task Shows_No_Model()
    {
        var viewModel = await LoadAsync(State("tiny", ModelStatus.Downloaded));

        Assert.Equal("No model", viewModel.Text);
        Assert.False(viewModel.HasModel);
    }

    [Fact]
    public async Task Shows_Switching()
    {
        var viewModel = await LoadAsync(State("base", ModelStatus.Active));

        _dictation.LoadingModelId.Returns("base");
        _dictation.LoadingChanged += Raise.Event<Action>();

        Assert.True(viewModel.IsSwitching);
    }

    private async Task<ActiveModelViewModel> LoadAsync(params ModelState[] states)
    {
        _models.GetModelsAsync().Returns(states);
        var viewModel = new ActiveModelViewModel(_models, _dictation);
        await viewModel.LoadAsync();

        return viewModel;
    }

    private static ModelState State(string id, ModelStatus status) => new(id, id, "", 1, status, 0, null);
}
