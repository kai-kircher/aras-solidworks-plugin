using FluentAssertions;
using SolidWorksAras.Core.Configuration;
using Xunit;

namespace SolidWorksAras.Core.Tests.Configuration
{
    public class PropertyMappingConfigTests
    {
        [Fact]
        public void DefaultConfig_ShouldHavePartMappings()
        {
            // Act - Load will create default if none exists
            var config = PropertyMappingConfig.Load();

            // Assert
            config.PartMappings.Should().NotBeEmpty();
            config.PartMappings.Should().Contain(m => m.SwProperty == "PartNo" && m.ArasProperty == "item_number");
        }

        [Fact]
        public void DefaultConfig_ShouldHaveCadDocMappings()
        {
            // Act
            var config = PropertyMappingConfig.Load();

            // Assert
            config.CadDocMappings.Should().NotBeEmpty();
        }

        [Fact]
        public void PropertyMapping_ShouldHaveCorrectDirections()
        {
            // Arrange
            var config = PropertyMappingConfig.Load();

            // Act & Assert
            var revisionMapping = config.PartMappings.Find(m => m.SwProperty == "Revision");
            revisionMapping.Should().NotBeNull();
            revisionMapping!.Direction.Should().Be(MappingDirection.ArasToSw);

            var materialMapping = config.PartMappings.Find(m => m.SwProperty == "Material");
            materialMapping.Should().NotBeNull();
            materialMapping!.Direction.Should().Be(MappingDirection.SwToAras);
        }
    }
}
