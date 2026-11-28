//   \\      /\  /\\
//  o \\ \  //\\// \\
//  |  \//\//       \\
// Copyright (c) i-Wallsmedia 2023-2026. All rights reserved.

// Licensed to the .NET Foundation under one or more agreements.
// See the LICENSE file in the project root for more information.

using Microsoft.Extensions.Configuration;
using System.Collections.Generic;
using Xunit;

namespace DotNetCore.Configuration.Formatter.Test
{
    public class FormatterUnitTest
    {
        IConfiguration configuration;
        string json =
@"
{
  ""Key1"": ""ConfigValue1"",
  ""Key2"": ""ConfigValue2"",
  ""section1"": {
    ""Key3"": ""ConfigValue3""

  },
  ""section2"": {
    ""Key4"": ""ConfigValue4""
  },
  ""section3"": {
    ""dev"": {
      ""KeyU"": ""ConfigValueDEV""
    },
    ""prod"": {
      ""KeyU"": ""ConfigValuePROD""
    }
  },

  ""testconfigkey1"": ""{Key1}-{section2:Key4}"",

}
";
        public FormatterUnitTest()
        {
            configuration = new ConfigurationBuilder().AddJsonStream(StreamHelpers.StringToStream(json)).Build();
        }

        [Fact]
        public void FormatKeyValueWithNameConfigurationRootOnly()
        {
            // Arrange 
            //"{Key1}-{section2:Key4}"
            var configKey = "testconfigkey1";
            var expected = "ConfigValue1-ConfigValue4";

            // Act
            var result = configuration.FormatKeyValue(configKey);

            // Assert
            Assert.Equal(expected, result);
        }

    }
}
