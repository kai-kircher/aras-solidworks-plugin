using FluentAssertions;
using SolidWorksAras.Core.Configuration;
using Xunit;

namespace SolidWorksAras.Core.Tests.Configuration
{
    public class PluginSettingsTests
    {
        [Fact]
        public void AddRecentUrl_ShouldAddUrlToList()
        {
            // Arrange
            var settings = new PluginSettings();
            var url = "https://test.aras.com";

            // Act
            settings.AddRecentUrl(url);

            // Assert
            settings.LastServerUrl.Should().Be(url);
            settings.RecentServerUrls.Should().Contain(url);
        }

        [Fact]
        public void AddRecentUrl_ShouldMoveExistingUrlToFront()
        {
            // Arrange
            var settings = new PluginSettings();
            settings.AddRecentUrl("https://first.com");
            settings.AddRecentUrl("https://second.com");
            settings.AddRecentUrl("https://third.com");

            // Act
            settings.AddRecentUrl("https://first.com");

            // Assert
            settings.RecentServerUrls[0].Should().Be("https://first.com");
            settings.RecentServerUrls.Should().HaveCount(3);
        }

        [Fact]
        public void AddRecentUrl_ShouldIgnoreEmptyUrls()
        {
            // Arrange
            var settings = new PluginSettings();

            // Act
            settings.AddRecentUrl("");
            settings.AddRecentUrl("   ");
            settings.AddRecentUrl(null!);

            // Assert
            settings.RecentServerUrls.Should().BeEmpty();
        }

        [Fact]
        public void AddRecentUrl_ShouldLimitToMaxUrls()
        {
            // Arrange
            var settings = new PluginSettings();

            // Act
            for (int i = 0; i < 15; i++)
            {
                settings.AddRecentUrl($"https://server{i}.com");
            }

            // Assert
            settings.RecentServerUrls.Should().HaveCount(10);
            settings.RecentServerUrls[0].Should().Be("https://server14.com");
        }
    }
}
