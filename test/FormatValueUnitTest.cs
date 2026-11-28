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
    public class FormatValueUnitTest
    {
        private readonly IConfigurationRoot configuration;

        public FormatValueUnitTest()
        {
            var keyValues = new Dictionary<string, string>
            {
                ["Key1"] = "Value1",
                ["Key2"] = "Value2",
                ["Key3"] = "Value3",
                ["Index"] = "1",
                ["Name"] = "Key2",
                ["Empty"] = "",
                ["NullValue"] = null,
                ["Nested"] = "{Key1}-{Key2}",
                ["DeepNested"] = "<{Nested}>",
                ["Section:Key"] = "SectionValue",
                ["Section:Inner:Key"] = "InnerValue",
                ["super-Value1-Value3"] = "SuperReplace",
                ["SelfRef"] = "{SelfRef}",
                ["SelfRefGrow"] = "x{SelfRefGrow}",
                ["SelfRefDefault"] = "{SelfRefDefault??Fallback}",
                ["CycleA"] = "a{CycleB}",
                ["CycleB"] = "b{CycleC}",
                ["CycleC"] = "c{CycleA}",
                ["Shared"] = "{Key1}",
                ["UsesSharedTwice"] = "{Shared}+{Shared}"
            };
            configuration = new ConfigurationBuilder().AddInMemoryCollection(keyValues).Build();
        }

        #region Nothing to format

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("   ")]
        [InlineData("plain text")]
        [InlineData("no braces ?? here")]
        public void FormatValue_NothingToFormat_ReturnsSameValue(string value)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(value, result);
        }

        [Fact]
        public void FormatValue_NoBraces_ReturnsSameInstance()
        {
            // Arrange
            var value = new string("plain text".ToCharArray());

            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Same(value, result);
        }

        [Theory]
        [InlineData("{Key1")]
        [InlineData("Key1}")]
        [InlineData("}{Key1")]
        [InlineData("}")]
        [InlineData("{")]
        public void FormatValue_UnpairedBraces_ReturnsSameValue(string value)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(value, result);
        }

        #endregion

        #region Resolving keys

        [Theory]
        [InlineData("{Key1}", "Value1")]
        [InlineData("head_{Key1}", "head_Value1")]
        [InlineData("{Key1}_tail", "Value1_tail")]
        [InlineData("head_{Key1}_tail", "head_Value1_tail")]
        [InlineData(" {Key1} ", " Value1 ")]
        [InlineData("{Key1}{Key2}", "Value1Value2")]
        [InlineData("{Key1}-{Key2}-{Key3}", "Value1-Value2-Value3")]
        [InlineData("{{Key1}", "{Value1")]
        [InlineData("{{Key1}}", "{Value1}")]
        [InlineData("{{{Key1}", "{{Value1")]
        [InlineData("}{Key1}", "}{Key1}")]
        public void FormatValue_ResolvesKeys(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("{key1}", "Value1")]
        [InlineData("{KEY1}", "Value1")]
        public void FormatValue_KeysAreCaseInsensitive(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("{Section:Key}", "SectionValue")]
        [InlineData("{Section:Inner:Key}", "InnerValue")]
        [InlineData("{section:inner:key}-{Key1}", "InnerValue-Value1")]
        public void FormatValue_ResolvesHierarchicalKeys(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(expected, result);
        }

        [Fact]
        public void FormatValue_ConfigurationSection_ResolvesKeysRelativeToTheSection()
        {
            // Arrange
            var section = configuration.GetSection("Section");

            // Act
            var result = FormatterExtensions.FormatValue("{Key}", section);

            // Assert
            Assert.Equal("SectionValue", result);
        }

        #endregion

        #region Nested and recursive references

        [Theory]
        [InlineData("{Key{Index}}", "Value1")]
        [InlineData("{{Name}}", "Value2")]
        [InlineData("{super-{Key1}-{Key3}}", "SuperReplace")]
        [InlineData("head_{Key{Index}}_tail", "head_Value1_tail")]
        public void FormatValue_ResolvesNestedExpressions(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("{Nested}", "Value1-Value2")]
        [InlineData("{DeepNested}", "<Value1-Value2>")]
        [InlineData("[{DeepNested}]", "[<Value1-Value2>]")]
        public void FormatValue_ResolvesExpressionsInsideResolvedValues(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(expected, result);
        }

        #endregion

        #region Not found keys

        [Theory]
        [InlineData("{Missing}", "{Missing}")]
        [InlineData("head_{Missing}", "head_{Missing}")]
        [InlineData("{Missing}_tail", "{Missing}_tail")]
        [InlineData("head_{Missing}_tail", "head_{Missing}_tail")]
        [InlineData("{}", "{}")]
        public void FormatValue_KeyNotFound_KeepsExpression(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("{Missing}{Key1}", "{Missing}{Key1}")]
        [InlineData("{Missing}-{Key1}", "{Missing}-{Key1}")]
        [InlineData("{Key1}-{Missing}", "Value1-{Missing}")]
        [InlineData("{Key1}-{Missing}-{Key2}", "Value1-{Missing}-{Key2}")]
        public void FormatValue_KeyNotFound_StopsSubstitution(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("{Empty}", "")]
        [InlineData("head_{Empty}_tail", "head__tail")]
        [InlineData("{NullValue}", "")]
        [InlineData("head_{NullValue}_tail", "head__tail")]
        public void FormatValue_ExistingKeyWithEmptyValue_ResolvesToEmptyString(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("{Empty??Default}", "")]
        [InlineData("{NullValue??Default}", "")]
        [InlineData("{Empty??null}", "")]
        public void FormatValue_ExistingKeyWithEmptyValue_IgnoresDefault(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(expected, result);
        }

        #endregion

        #region Default values

        [Theory]
        [InlineData("{Missing??Default}", "Default")]
        [InlineData("head_{Missing??Default}_tail", "head_Default_tail")]
        [InlineData("{Missing??Default}-{Missing2??Default2}", "Default-Default2")]
        [InlineData("{Missing??A??B}", "A")]
        [InlineData("{Missing??A??B??C}", "A")]
        [InlineData("{Missing??}", "")]
        [InlineData("{Missing????}", "")]
        [InlineData("head_{Missing??}_tail", "head__tail")]
        [InlineData("{??Missing}", "")]
        [InlineData("{??}", "")]
        public void FormatValue_KeyNotFound_UsesDefault(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("{Key1??Default}", "Value1")]
        [InlineData("{Key1??}", "Value1")]
        [InlineData("{Key1??null}", "Value1")]
        [InlineData("{Key1??{Missing}}", "Value1")]
        [InlineData("{??Key1}", "Value1")]
        [InlineData("{Key1????}", "Value1")]
        public void FormatValue_KeyFound_IgnoresDefault(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("{Missing??{Key2}}", "Value2")]
        [InlineData("{Missing??{Missing2??{Key3}}}", "Value3")]
        [InlineData("{Missing??{Missing2??Default}}", "Default")]
        [InlineData("{Missing??{Missing2}}", "?Missing2?")]
        [InlineData("{Missing??{Missing}}", "?Missing?")]
        [InlineData("{Missing??{Key{Index}}}", "Value1")]
        [InlineData("{Missing??{Missing2??}}", "")]
        public void FormatValue_KeyNotFound_UsesDefaultReference(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("{Missing??Default}", "Default")]
        [InlineData("{Key1??Default}", "Default")]
        [InlineData("{Missing}", "{Missing}")]
        [InlineData("{Missing??}", "")]
        [InlineData("{Missing??null}", null)]
        public void FormatValue_NoConfiguration_ResolvesOnlyDefaults(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value);

            // Assert
            Assert.Equal(expected, result);
        }

        #endregion

        #region Cyclic references

        [Theory]
        [InlineData("{SelfRef}", "{SelfRef}")]
        [InlineData("head_{SelfRef}_tail", "head_{SelfRef}_tail")]
        [InlineData("{selfref}", "{SelfRef}")]
        [InlineData("{SelfRefGrow}", "x{SelfRefGrow}")]
        [InlineData("{SelfRefDefault}", "Fallback")]
        [InlineData("{CycleA}", "abc{CycleA}")]
        [InlineData("{CycleB}", "bca{CycleB}")]
        [InlineData("{CycleA??Default}", "abc{CycleA}")]
        public void FormatValue_CyclicReference_TerminatesAndKeepsCyclicExpression(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("{SelfRef}{Key1}", "{SelfRef}{Key1}")]
        [InlineData("{Key1}{SelfRef}{Key2}", "Value1{SelfRef}{Key2}")]
        public void FormatValue_CyclicReference_StopsSubstitution(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("{Shared}", "Value1")]
        [InlineData("{Shared}-{Shared}", "Value1-Value1")]
        [InlineData("{UsesSharedTwice}", "Value1+Value1")]
        public void FormatValue_RepeatedNonCyclicReference_IsResolved(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(expected, result);
        }

        [Fact]
        public void ConfigurationFormatter_Indexer_CyclicReference_Terminates()
        {
            // Arrange
            var formatter = configuration.ApplyConfigurationFormatter();

            // Act
            var result = formatter["SelfRef"];

            // Assert
            Assert.Equal("{SelfRef}", result);
        }

        #endregion

        #region Null default

        [Theory]
        [InlineData("{Missing??null}", null)]
        [InlineData("{Missing??null}{Missing2??null}", null)]
        [InlineData("{Missing??{Missing2??null}}", null)]
        [InlineData("{Missing??null}x", "x")]
        [InlineData("x{Missing??null}", "x")]
        [InlineData("x{Missing??null}y", "xy")]
        [InlineData("{Missing??null}{Key1}", "Value1")]
        [InlineData("{Missing??null}{Empty}", null)]
        public void FormatValue_NullDefault_ReturnsNullOnlyWhenResultIsEmpty(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("{Missing??Null}", "Null")]
        [InlineData("{Missing??NULL}", "NULL")]
        [InlineData("{Missing??nul}", "nul")]
        public void FormatValue_NullDefault_IsCaseSensitive(string value, string expected)
        {
            // Act
            var result = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal(expected, result);
        }

        #endregion

        #region Configuration formatter

        [Fact]
        public void FormatValue_WithConfigurationFormatter_CachesConfigurationKeys()
        {
            // Arrange
            var formatter = new ConfigurationFormatter(configuration);
            Assert.Null(formatter.ConfigurationHashKeys);

            // Act
            // The keys are cached when a key is not resolved directly and the complex key lookup is used.
            var result = FormatterExtensions.FormatValue("{Key1}-{Missing}", configuration, formatter);

            // Assert
            Assert.Equal("Value1-{Missing}", result);
            Assert.NotNull(formatter.ConfigurationHashKeys);
            Assert.Contains("Empty", formatter.ConfigurationHashKeys);
            Assert.Contains("Key1", formatter.ConfigurationHashKeys);
        }

        [Fact]
        public void FormatValue_WithConfigurationFormatter_ResolvesSameAsWithout()
        {
            // Arrange
            var formatter = new ConfigurationFormatter(configuration);
            var value = "{DeepNested}-{Missing??Default}-{Section:Key}-{Empty}";

            // Act
            var withFormatter = FormatterExtensions.FormatValue(value, configuration, formatter);
            var withoutFormatter = FormatterExtensions.FormatValue(value, configuration);

            // Assert
            Assert.Equal("<Value1-Value2>-Default-SectionValue-", withoutFormatter);
            Assert.Equal(withoutFormatter, withFormatter);
        }

        [Fact]
        public void FormatValue_ConfigurationChangedAfterKeysCached_ResolvesNewKey()
        {
            // Arrange
            var formatter = new ConfigurationFormatter(configuration);
            FormatterExtensions.FormatValue("{Missing}", configuration, formatter);
            configuration["NewKey"] = "NewValue";

            // Act
            var result = FormatterExtensions.FormatValue("{NewKey}", configuration, formatter);

            // Assert
            Assert.Equal("NewValue", result);
        }

        #endregion

        #region Formatted configuration

        [Fact]
        public void ConfigurationFormatter_Indexer_FormatsValue()
        {
            // Arrange
            configuration["Template"] = "{Key1}-{Missing??Default}-{Nested}";
            var formatter = configuration.ApplyConfigurationFormatter();

            // Act
            var result = formatter["Template"];

            // Assert
            Assert.Equal("Value1-Default-Value1-Value2", result);
        }

        [Fact]
        public void ConfigurationSectionFormatter_ValueAndIndexer_FormatValue()
        {
            // Arrange
            configuration["Templates:One"] = "{Key1}";
            configuration["Templates:Two"] = "{Missing??null}";
            var formatter = configuration.ApplyConfigurationFormatter();

            // Act
            var section = formatter.GetSection("Templates");
            var one = formatter.GetSection("Templates:One").Value;

            // Assert
            Assert.Equal("Value1", section["One"]);
            Assert.Null(section["Two"]);
            Assert.Equal("Value1", one);
        }

        #endregion
    }
}
