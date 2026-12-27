using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace MoreCheckmarks.Tests
{
    public sealed class ServerConfigTests : IDisposable
    {
        private readonly string _folder = Directory.CreateTempSubdirectory("MoreCheckmarks-config-").FullName;
        private readonly List<string> _errors = new List<string>();

        private string ConfigFile => Path.Combine(_folder, "config.json");

        public void Dispose() => Directory.Delete(_folder, true);

        private MoreCheckmarksServerConfig Load() => MoreCheckmarksServerConfig.LoadOrCreate(_folder, _errors.Add);

        [Fact]
        public void AMissingFileIsCreatedWithTheDefaults()
        {
            var config = Load();
            Assert.True(config.HideInactiveEventQuests);
            Assert.Empty(config.ExcludedQuestIds);
            Assert.Contains("excludedQuestIds", File.ReadAllText(ConfigFile));
            Assert.Empty(_errors);
        }

        [Fact]
        public void AGoodFileIsReadAndLeftAlone()
        {
            const string text = "{ \"hideInactiveEventQuests\": false, \"excludedQuestIds\": [\"a\", \"b\"] }";
            File.WriteAllText(ConfigFile, text);
            var config = Load();
            Assert.False(config.HideInactiveEventQuests);
            Assert.Equal(new[] { "a", "b" }, config.ExcludedQuestIds);
            Assert.Equal(text, File.ReadAllText(ConfigFile));
            Assert.Empty(_errors);
        }

        [Theory]
        [InlineData("{ \"hideInactiveEventQuests\": false \"excludedQuestIds\": [\"a\"] }")] // a missing comma
        [InlineData("{ \"excludedQuestIds\": \"a\" }")]
        [InlineData("null")]
        [InlineData("")]
        public void AFileThatCannotBeReadIsReportedAndLeftAlone(string text)
        {
            File.WriteAllText(ConfigFile, text);
            var config = Load();
            Assert.True(config.HideInactiveEventQuests);
            Assert.Empty(config.ExcludedQuestIds);
            Assert.Equal(text, File.ReadAllText(ConfigFile));
            Assert.Contains(ConfigFile, Assert.Single(_errors));
        }

        [Fact]
        public void AFileInUseIsReportedAndLeftAlone()
        {
            const string text = "{ \"excludedQuestIds\": [\"a\"] }";
            File.WriteAllText(ConfigFile, text);
            using (new FileStream(ConfigFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Assert.Empty(Load().ExcludedQuestIds);
            Assert.Equal(text, File.ReadAllText(ConfigFile));
            Assert.Contains(ConfigFile, Assert.Single(_errors));
        }

        [Fact]
        public void AListThatIsNullIsEmpty()
        {
            File.WriteAllText(ConfigFile, "{ \"excludedQuestIds\": null }");
            Assert.Empty(Load().ExcludedQuestIds);
            Assert.Empty(_errors);
        }
    }
}
