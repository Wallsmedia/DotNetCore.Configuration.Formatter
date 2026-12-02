//   \\      /\  /\\
//  o \\ \  //\\// \\
//  |  \//\//       \\
// Copyright (c) i-Wallsmedia 2023. All rights reserved.

// Licensed to the .NET Foundation under one or more agreements.
// See the LICENSE file in the project root for more information.

using Microsoft.Extensions.Configuration;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace DotNetCore.Configuration.Formatter.Test
{
    public class SectionReferenceUnitTest
    {
        public class ServerSettings
        {
            public string Host { get; set; }
            public int Port { get; set; }
        }

        public class AppSettings
        {
            public ServerSettings Primary { get; set; }
            public ServerSettings Backup { get; set; }
            public ServerSettings Alias { get; set; }
            public ServerSettings Shared { get; set; }
            public ServerSettings Missing { get; set; }
        }

        private readonly IConfigurationRoot configuration;
        private readonly ConfigurationFormatter formatter;

        public SectionReferenceUnitTest()
        {
            var keyValues = new Dictionary<string, string>
            {
                ["Domain"] = "example.com",
                ["host_env"] = "dev",

                ["Servers:loc:Host"] = "localhost",
                ["Servers:loc:Port"] = "5000",
                ["Servers:dev:Host"] = "dev-host",
                ["Servers:dev:Port"] = "6000",
                ["Servers:Common:Host"] = "{Domain}",
                ["Servers:Common:Port"] = "443",

                ["App:Primary"] = "{@Servers:{host_env??loc}}",
                ["App:Backup"] = "{@Servers:uat??Servers:loc}",
                ["App:Alias"] = "{@App:Primary}",
                ["App:Shared"] = "{@Servers:Common}",
                ["App:Missing"] = "{@Nope}",
                ["App:Leaf"] = "{@Domain}",
                ["App:Mixed"] = "{@Servers:loc}-{Domain}",
                ["App:SelfRef"] = "{@App:SelfRef}",
                ["App:CycleA"] = "{@App:CycleB}",
                ["App:CycleB"] = "{@App:CycleA}",
                ["App:Unclosed"] = "{@Servers:loc"
            };
            configuration = new ConfigurationBuilder().AddInMemoryCollection(keyValues).Build();
            formatter = configuration.ApplyConfigurationFormatter();
        }

        [Fact]
        public void Bind_SectionReference_UsesReferencedSection()
        {
            // Act
            var settings = configuration.GetFormatted<AppSettings>("App");

            // Assert
            Assert.Equal("dev-host", settings.Primary.Host);
            Assert.Equal(6000, settings.Primary.Port);
        }

        [Fact]
        public void Bind_SectionReference_UsesDefaultSectionWhenSectionIsNotFound()
        {
            // Act
            var settings = configuration.GetFormatted<AppSettings>("App");

            // Assert
            Assert.Equal("localhost", settings.Backup.Host);
            Assert.Equal(5000, settings.Backup.Port);
        }

        [Fact]
        public void Bind_ChainOfSectionReferences_UsesFinalSection()
        {
            // Act
            var settings = configuration.GetFormatted<AppSettings>("App");

            // Assert
            Assert.Equal("dev-host", settings.Alias.Host);
            Assert.Equal(6000, settings.Alias.Port);
        }

        [Fact]
        public void Bind_SectionReference_FormatsValuesOfReferencedSection()
        {
            // Act
            var settings = configuration.GetFormatted<AppSettings>("App");

            // Assert
            Assert.Equal("example.com", settings.Shared.Host);
            Assert.Equal(443, settings.Shared.Port);
        }

        [Fact]
        public void Bind_SectionReferenceNotFound_DoesNotBind()
        {
            // Act
            var settings = configuration.GetFormatted<AppSettings>("App");

            // Assert
            Assert.Null(settings.Missing);
        }

        [Fact]
        public void Section_SectionReference_ExposesChildrenOfReferencedSection()
        {
            // Act
            var section = formatter.GetSection("App:Primary");
            var children = section.GetChildren().ToList();

            // Assert
            Assert.Equal(new[] { "Host", "Port" }, children.Select(c => c.Key).OrderBy(k => k));
            Assert.Equal("dev-host", section["Host"]);
            Assert.Equal("6000", section.GetSection("Port").Value);
            Assert.Null(section.Value);
        }

        [Fact]
        public void Section_SectionReference_KeepsOwnKeyAndPath()
        {
            // Act
            var section = formatter.GetSection("App:Primary");

            // Assert
            Assert.Equal("Primary", section.Key);
            Assert.Equal("App:Primary", section.Path);
        }

        [Fact]
        public void Section_SectionReference_ChildrenAreFormatted()
        {
            // Act
            var section = formatter.GetSection("App:Shared");

            // Assert
            Assert.Equal("example.com", section["Host"]);
            Assert.Equal("example.com", section.GetChildren().Single(c => c.Key == "Host").Value);
        }

        [Fact]
        public void Section_SectionReferenceToValue_ReturnsValueOfReferencedSection()
        {
            // Act
            var section = formatter.GetSection("App:Leaf");

            // Assert
            Assert.Equal("example.com", section.Value);
        }

        [Fact]
        public void Section_SectionReferenceNotFound_KeepsReferenceAsValue()
        {
            // Act
            var section = formatter.GetSection("App:Missing");

            // Assert
            Assert.Equal("{@Nope}", section.Value);
            Assert.Empty(section.GetChildren());
        }

        [Theory]
        [InlineData("App:SelfRef", "{@App:SelfRef}")]
        [InlineData("App:CycleA", "{@App:CycleB}")]
        [InlineData("App:CycleB", "{@App:CycleA}")]
        public void Section_CyclicSectionReference_KeepsReferenceAsValue(string path, string expected)
        {
            // Act
            var section = formatter.GetSection(path);

            // Assert
            Assert.Equal(expected, section.Value);
            Assert.Empty(section.GetChildren());
        }

        [Theory]
        [InlineData("App:Mixed", "{@Servers:loc}-{Domain}")]
        [InlineData("App:Unclosed", "{@Servers:loc")]
        public void Section_NotSingleSectionReference_IsNotResolved(string path, string expected)
        {
            // Act
            var section = formatter.GetSection(path);

            // Assert
            Assert.Equal(expected, section.Value);
            Assert.Empty(section.GetChildren());
        }

        [Theory]
        [InlineData("{@Key}", "{@Key}")]
        [InlineData("{@Key??Default}", "{@Key??Default}")]
        [InlineData("{@Servers:loc}", "{@Servers:loc}")]
        [InlineData("head_{@Key}_tail", "head_{@Key}_tail")]
        [InlineData("{Domain}-{@Key}", "example.com-{@Key}")]
        [InlineData("{@Key}-{Domain}", "{@Key}-{Domain}")]
        [InlineData("{Missing??{@Key}}", "{Missing??{@Key}}")]
        [InlineData("{@Servers:{host_env}}", "{@Servers:dev}")]
        public void FormatValue_SectionReference_IsNotResolvedAsKey(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(expected, result);
        }

        [Fact]
        public void FormatValue_KeyNamedAsSectionReference_IsNotResolved()
        {
            // Arrange
            configuration["@Key"] = "NotUsed";

            // Act
            var result = FormatterExtensions.FormatValue("{@Key}", configuration);

            // Assert
            Assert.Equal("{@Key}", result);
        }

        private const string ReadmeJson = @"
{
  ""host_env"": ""dev"",
  ""Domain"": ""example.com"",

  ""Servers"": {
    ""loc"":    { ""Host"": ""localhost"", ""Port"": 5000 },
    ""dev"":    { ""Host"": ""dev-host"",  ""Port"": 6000 },
    ""Common"": { ""Host"": ""{Domain}"",   ""Port"": 443 }
  },

  ""ApiUrl"": ""https://{Servers:dev:Host}:{Servers:dev:Port}/api"",

  ""App"": {
    ""Primary"": ""{@Servers:{host_env??loc}}"",
    ""Backup"":  ""{@Servers:uat??Servers:loc}"",
    ""Alias"":   ""{@App:Primary}"",
    ""Shared"":  ""{@Servers:Common}"",
    ""Missing"": ""{@Servers:none}""
  }
}";

        [Fact]
        public void Readme_Example_Binds_ReferencedSections()
        {
            // Arrange
            var readmeConfiguration = new ConfigurationBuilder().AddJsonStream(StreamHelpers.StringToStream(ReadmeJson)).Build();

            // Act
            var app = readmeConfiguration.GetFormatted<AppSettings>("App");

            // Assert
            Assert.Equal(("dev-host", 6000), (app.Primary.Host, app.Primary.Port));
            Assert.Equal(("localhost", 5000), (app.Backup.Host, app.Backup.Port));
            Assert.Equal(("dev-host", 6000), (app.Alias.Host, app.Alias.Port));
            Assert.Equal(("example.com", 443), (app.Shared.Host, app.Shared.Port));
            Assert.Null(app.Missing);
        }

        [Fact]
        public void Readme_Example_ReadsSectionsThroughFormatter()
        {
            // Arrange
            var readmeConfiguration = new ConfigurationBuilder().AddJsonStream(StreamHelpers.StringToStream(ReadmeJson)).Build();
            var readmeFormatter = readmeConfiguration.ApplyConfigurationFormatter();

            // Act
            var primary = readmeFormatter.GetSection("App:Primary");
            var shared = readmeFormatter.GetSection("App:Shared");
            var missing = readmeFormatter.GetSection("App:Missing");

            // Assert
            Assert.Equal("https://dev-host:6000/api", readmeFormatter["ApiUrl"]);
            Assert.Equal("dev-host", primary["Host"]);
            Assert.Equal("6000", primary.GetSection("Port").Value);
            Assert.Equal(new[] { "Host", "Port" }, primary.GetChildren().Select(c => c.Key));
            Assert.Equal("example.com", shared["Host"]);
            Assert.Equal("{@Servers:none}", missing.Value);
            Assert.Empty(missing.GetChildren());
        }

        [Fact]
        public void Readme_Example_WithoutHostEnv_UsesDefaultSection()
        {
            // Arrange
            var json = ReadmeJson.Replace("\"host_env\": \"dev\",", string.Empty);
            var readmeConfiguration = new ConfigurationBuilder().AddJsonStream(StreamHelpers.StringToStream(json)).Build();

            // Act
            var app = readmeConfiguration.GetFormatted<AppSettings>("App");

            // Assert
            Assert.Null(readmeConfiguration["host_env"]);
            Assert.Equal(("localhost", 5000), (app.Primary.Host, app.Primary.Port));
        }
    }
}
