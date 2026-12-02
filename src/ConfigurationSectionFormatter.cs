//   \\      /\  /\\
//  o \\ \  //\\// \\
//  |  \//\//       \\
// Copyright (c) i-Wallsmedia 2023-2026. All rights reserved.

// Licensed to the .NET Foundation under one or more agreements.
// See the LICENSE file in the project root for more information.

using Microsoft.Extensions.Primitives;
using System.Collections.Generic;
using System.Linq;

namespace Microsoft.Extensions.Configuration;

/// <summary>
/// Represents a section of application configuration values wrapped by a formatter.
/// </summary>
public class ConfigurationSectionFormatter : IConfigurationSection
{

    private readonly IConfigurationSection _section;

    /// <summary>
    /// Gets the configuration root associated with this section.
    /// </summary>
    public IConfiguration Root { get; }

    /// <summary>
    /// Gets the <see cref="ConfigurationFormatter"/> associated with this section.
    /// </summary>
    public ConfigurationFormatter ConfigurationFormatter { get; }

    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    /// <param name="section">The configuration section to wrap with a formatter.</param>
    /// <param name="root">The configuration root.</param>
    /// <param name="configurationFormatter">The parent configuration formatter.</param>
    public ConfigurationSectionFormatter(IConfigurationSection section, IConfiguration root, ConfigurationFormatter configurationFormatter)
    {
        _section = section;
        Root = root;
        ConfigurationFormatter = configurationFormatter;
    }

    /// <summary>
    /// Gets or sets a configuration value.
    /// The configuration value will be formatted.
    /// If the value of this section is a section reference <c>{@Section}</c>, the key is looked for in the referenced section.
    /// </summary>
    /// <param name="key">The configuration key.</param>
    /// <returns>The configuration value.</returns>
    public string this[string key]
    {
        get
        {
            var val = Source[key];
            return FormatterExtensions.FormatValue(val, Root, ConfigurationFormatter);
        }
        set => Source[key] = value;
    }

    // The section to read from: the referenced section if the value of this section is a section reference {@Section}; otherwise this section.
    private IConfigurationSection Source
    {
        get
        {
            if (Root == null)
            {
                return _section;
            }
            return FormatterExtensions.ResolveSectionReference(_section, Root, ConfigurationFormatter) ?? _section;
        }
    }

    /// <summary>
    /// Gets the immediate descendant configuration sub-sections.
    /// The children will be wrapped with <see cref="ConfigurationSectionFormatter"></see>
    /// If the value of this section is a section reference <c>{@Section}</c>, the children of the referenced section are returned.
    /// </summary>
    /// <returns>The configuration sub-sections.</returns>
    public IEnumerable<IConfigurationSection> GetChildren()
    {
        return Source.GetChildren().Select(s => s.ApplyConfigurationFormatter(Root, ConfigurationFormatter));
    }

    /// <summary>
    /// Returns a <see cref="IChangeToken"/> that can be used to observe when this configuration is reloaded.
    /// </summary>
    /// <returns>A <see cref="IChangeToken"/>.</returns>
    public IChangeToken GetReloadToken()
    {
        return _section.GetReloadToken();

    }

    /// <summary>
    /// Gets a configuration sub-section with the specified key.
    /// The section will be wrapped with <see cref="ConfigurationSectionFormatter"></see>
    /// If the value of this section is a section reference <c>{@Section}</c>, the sub-section of the referenced section is returned.
    /// </summary>
    /// <param name="key">The key of the configuration section.</param>
    /// <returns>The <see cref="IConfigurationSection"/>.</returns>
    /// <remarks>
    ///     This method will never return <c>null</c>. If no matching sub-section is found with the specified key,
    ///     an empty <see cref="IConfigurationSection"/> will be returned.
    /// </remarks>
    public IConfigurationSection GetSection(string key)
    {
        return Source.GetSection(key).ApplyConfigurationFormatter(Root, ConfigurationFormatter);
    }

    #region IConfigurationSection

    /// <summary>
    ///   Gets the key this section occupies in its parent.
    /// </summary>
    public string Key => _section.Key;

    /// <summary>
    /// Gets the full path to this section within the Microsoft.Extensions.Configuration.IConfiguration.
    /// </summary>
    public string Path => _section.Path;

    /// <summary>
    /// Gets or sets the section value.
    /// The Configuration formatter of root section will be applied while it gets value. 
    /// If the value of this section is a section reference <c>{@Section}</c>, the value of the referenced section is returned.
    /// </summary>
    public string Value
    {
        get => FormatterExtensions.FormatValue(Source.Value, Root, ConfigurationFormatter);
        set => _section.Value = value;
    }

    #endregion
}
