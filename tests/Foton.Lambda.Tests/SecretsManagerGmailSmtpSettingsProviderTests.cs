using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;
using Foton.Lambda.Email;
using Moq;

namespace Foton.Lambda.Tests;

public sealed class SecretsManagerGmailSmtpSettingsProviderTests
{
    [Fact]
    public async Task GetAsync_ReadsAndCachesSecret()
    {
        var secretsManager = new Mock<IAmazonSecretsManager>();
        secretsManager
            .Setup(client => client.GetSecretValueAsync(
                It.Is<GetSecretValueRequest>(
                    request => request.SecretId == "higgs-ev/prod/gmail-smtp"),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetSecretValueResponse
            {
                SecretString =
                    """{"username":"notificacoes@gmail.com","appPassword":"abcdefghijklmnop"}"""
            });
        var provider = new SecretsManagerGmailSmtpSettingsProvider(
            secretsManager.Object,
            "higgs-ev/prod/gmail-smtp");

        var first = await provider.GetAsync(CancellationToken.None);
        var second = await provider.GetAsync(CancellationToken.None);

        Assert.Same(first, second);
        Assert.Equal("notificacoes@gmail.com", first.Username);
        secretsManager.Verify(
            client => client.GetSecretValueAsync(
                It.IsAny<GetSecretValueRequest>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
