using System;
using FluentAssertions;
using SolidWorksAras.Core.Aras;
using SolidWorksAras.Core.Configuration;
using Xunit;

namespace SolidWorksAras.Core.Tests.Aras
{
    public class ArasClientTests
    {
        [Fact]
        public void Constructor_ShouldCreateInstance()
        {
            // Arrange
            var connectionProfile = new ConnectionProfile();

            // Act
            var client = new ArasClient(connectionProfile);

            // Assert
            client.Should().NotBeNull();
        }

        [Fact]
        public void SearchPartsAsync_ShouldThrowWhenNotConnected()
        {
            // Arrange
            var connectionProfile = new ConnectionProfile(); // Not connected
            var client = new ArasClient(connectionProfile);

            // Act
            Func<System.Threading.Tasks.Task> act = async () => await client.SearchPartsAsync();

            // Assert
            act.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*Not connected*");
        }
    }

    public class ConnectionProfileTests
    {
        [Fact]
        public void IsConnected_ShouldBeFalseByDefault()
        {
            // Arrange & Act
            var profile = new ConnectionProfile();

            // Assert
            profile.IsConnected.Should().BeFalse();
        }

        [Fact]
        public void IsConnected_ShouldBeTrueWithValidToken()
        {
            // Arrange
            var profile = new ConnectionProfile
            {
                AccessToken = "test-token",
                TokenExpiry = DateTime.UtcNow.AddHours(1)
            };

            // Assert
            profile.IsConnected.Should().BeTrue();
        }

        [Fact]
        public void IsConnected_ShouldBeFalseWithExpiredToken()
        {
            // Arrange
            var profile = new ConnectionProfile
            {
                AccessToken = "test-token",
                TokenExpiry = DateTime.UtcNow.AddHours(-1) // Expired
            };

            // Assert
            profile.IsConnected.Should().BeFalse();
        }

        [Fact]
        public void Clear_ShouldResetAllFields()
        {
            // Arrange
            var profile = new ConnectionProfile
            {
                AccessToken = "test-token",
                UserId = "user-123",
                UserName = "testuser",
                TokenExpiry = DateTime.UtcNow.AddHours(1)
            };

            // Act
            profile.Clear();

            // Assert
            profile.AccessToken.Should().BeEmpty();
            profile.UserId.Should().BeEmpty();
            profile.UserName.Should().BeEmpty();
            profile.IsConnected.Should().BeFalse();
        }

        [Fact]
        public void ODataUrl_ShouldBeFormattedCorrectly()
        {
            // Arrange
            var profile = new ConnectionProfile
            {
                ServerUrl = "https://aras.company.com/InnovatorServer"
            };

            // Assert
            profile.ODataUrl.Should().Be("https://aras.company.com/InnovatorServer/server/odata");
        }

        [Fact]
        public void ODataUrl_ShouldHandleTrailingSlash()
        {
            // Arrange
            var profile = new ConnectionProfile
            {
                ServerUrl = "https://aras.company.com/InnovatorServer/"
            };

            // Assert
            profile.ODataUrl.Should().Be("https://aras.company.com/InnovatorServer/server/odata");
        }
    }
}
