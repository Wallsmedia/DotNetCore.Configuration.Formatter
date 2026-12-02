//   \\      /\  /\\
//  o \\ \  //\\// \\
//  |  \//\//       \\
// Copyright (c) i-Wallsmedia 2023-2026. All rights reserved.

// Licensed to the .NET Foundation under one or more agreements.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Microsoft.Extensions.Configuration;

/// <summary>
/// Provides extension methods that resolve the named format items like <c>{KeyName}</c>, <c>{KeyName??Default}</c>,
/// <c>{KeyName??}</c> and <c>{KeyName??null}</c> with values from <see cref="IConfiguration"/>.
/// </summary>
public static class FormatterExtensions
{
    /// <summary>
    /// Extension members for <see cref="string"/>.
    /// </summary>
    /// <param name="value">A string to format.</param>
    extension(string value)
    {
        /// <summary>
        /// Formats the string by substituting format expressions with key values from the configuration. 
        /// </summary>
        /// <param name="configuration">The configuration instance.</param>
        /// <example>
        ///     // Configuration: "Key-1" = "Value-1", "Key-Value-1" = "Complex-Value-1"
        ///     var format = "Get the {Key-1} and complex: {Key-{Key-1}} and {none??Default}";
        ///     var formatted = format.FormatString(configuration);
        /// 
        ///    Formatted string will be 
        ///        "Get the Value-1 and complex: Complex-Value-1 and Default"
        /// </example>
        /// <returns>The formatted string.</returns>
        public string FormatString(IConfiguration configuration)
        {
            return FormatValue(value, configuration);
        }
    }

    /// <summary>
    /// Extension members for <see cref="IConfiguration"/>.
    /// </summary>
    /// <param name="configuration">The configuration instance.</param>
    extension(IConfiguration configuration)
    {
        /// <summary>
        /// Binds the configuration section named as the type <typeparamref name="T"/> to a new instance of that type.
        /// The configuration values will be formatted.
        /// </summary>
        /// <typeparam name="T">The type of the new instance to bind and the section name.</typeparam>
        /// <returns>The new instance if successful, null otherwise.</returns>
        public T GetTypeNameFormatted<T>()
        {
            return (T)GetFormatted(configuration, typeof(T), typeof(T).Name);
        }

        /// <summary>
        /// Attempts to bind the configuration instance to a new instance of type <typeparamref name="T"/>.
        /// If this configuration section has a value, that will be used.
        /// Otherwise binding by matching property names against configuration keys recursively.
        /// The configuration values will be formatted.
        /// </summary>
        /// <typeparam name="T">The type of the new instance to bind.</typeparam>
        /// <param name="section">The configuration section.</param>
        /// <returns>The new instance if successful, null otherwise.</returns>
        public T GetFormatted<T>(string section = null)
        {
            return (T)GetFormatted(configuration, typeof(T), section);
        }

        /// <summary>
        /// Attempts to bind the configuration instance to a new instance of the specified type.
        /// If this configuration section has a value, that will be used.
        /// Otherwise binding by matching property names against configuration keys recursively.
        /// The configuration values will be formatted.
        /// </summary>
        /// <param name="type">The type of the new instance to bind.</param>
        /// <param name="section">The configuration section.</param>
        /// <returns>The new instance if successful, null otherwise.</returns>
        public object GetFormatted(Type type, string section)
        {
            var wrapped = configuration.ApplyConfigurationFormatter();
            if (section != null)
            {
                return wrapped.GetSection(section).Get(type);
            }
            return wrapped.Get(type);
        }

        /// <summary>
        /// Wraps <see cref="IConfiguration"/> with <see cref="ConfigurationFormatter"/>.
        /// </summary>
        /// <returns>The wrapped configuration.</returns>
        public ConfigurationFormatter ApplyConfigurationFormatter()
        {
            return new ConfigurationFormatter(configuration);
        }

        /// <summary>
        /// Formats the key value of the configuration.
        /// Gets the configuration value by a key and formats it.
        /// </summary>
        /// <param name="key">The configuration key.</param>
        /// <param name="configurationFormatter">The configuration formatter; optional.</param>
        /// <returns>The formatted value.</returns>
        public string FormatKeyValue(string key, ConfigurationFormatter configurationFormatter = null)
        {
            var value = configuration[key];
            return FormatValue(value, configuration, configurationFormatter);
        }

        /// <summary>
        /// Resolve the key value of the configuration.
        /// Gets the configuration value by a key, formats it and stores it back.
        /// </summary>
        /// <param name="key">The configuration key.</param>
        /// <returns>True if the key value has been changed.</returns>
        public bool ResolveKeyValue(string key)
        {
            var oldValue = configuration[key];
            var newValue = FormatValue(oldValue, configuration);
            configuration[key] = newValue;
            newValue = configuration[key];
            return oldValue != newValue;
        }

        /// <summary>
        /// Resolve all key values of the configuration.
        /// Gets the configuration values by keys, formats them and stores them back.
        /// Supported only for <see cref="IConfigurationRoot"/>.
        /// </summary>
        /// <returns>True if the configuration is <see cref="IConfigurationRoot"/> and the keys values might have been changed; otherwise false.</returns>
        public bool ResolveAllKeyValues()
        {
            if (configuration is IConfigurationRoot rootConfiguration)
            {
                var keys = rootConfiguration.AllConfigurationKeys();
                foreach (var key in keys)
                {
                    var oldValue = configuration[key];
                    if (oldValue != null && oldValue.IndexOf('{') != -1)
                    {
                        configuration[key] = FormatValue(oldValue, configuration);
                    }
                }
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Extension members for <see cref="IConfigurationSection"/>.
    /// </summary>
    /// <param name="configurationSection">The configuration section instance.</param>
    extension(IConfigurationSection configurationSection)
    {
        /// <summary>
        /// Wraps <see cref="IConfigurationSection"/> with <see cref="ConfigurationSectionFormatter"/>.
        /// </summary>
        /// <param name="configuration">The configuration instance.</param>
        /// <param name="configurationFormatter">The parent configuration formatter.</param>
        /// <returns>The wrapped configuration section.</returns>
        public ConfigurationSectionFormatter ApplyConfigurationFormatter(IConfiguration configuration, ConfigurationFormatter configurationFormatter)
        {
            return new ConfigurationSectionFormatter(configurationSection, configuration, configurationFormatter);
        }
    }

    /// <summary>
    /// Formats the value by substituting the format expressions with the key values of the configuration.
    /// </summary>
    /// <remarks>
    /// Supported expressions:
    /// <c>{Key}</c> - replaced with the key value; if the key is not found, the expression is kept and the substitution stops;
    /// <c>{Key??Default}</c> - replaced with the default if the key is not found;
    /// <c>{Key??}</c> - replaced with an empty string if the key is not found;
    /// <c>{Key??null}</c> - the result will be <c>null</c> if the key is not found and nothing else is left in the string;
    /// <c>{{Key2}Key1}</c> - the nested expressions are resolved from the inside out;
    /// the expressions inside a resolved key value are resolved too.
    /// A key that references itself, directly or through other keys, e.g. <c>A={A}</c>, is treated as a key that is not found.
    /// </remarks>
    /// <param name="value">The string to format.</param>
    /// <param name="configuration">The configuration instance; if null, no key will be resolved.</param>
    /// <param name="configurationFormatter">The configuration formatter; optional. It caches the configuration keys.</param>
    /// <returns>The formatted value.</returns>
    public static string FormatValue(string value, IConfiguration configuration = null, ConfigurationFormatter configurationFormatter = null)
    {
        // Fast path for the most common case: nothing to format.
        if (string.IsNullOrWhiteSpace(value) || value.IndexOf('{') < 0)
        {
            return value;
        }

        bool isNullDefaultUsed = false;
        var result = FormatExpressions(value, configuration, configurationFormatter, null, ref isNullDefaultUsed, out _);

        if (isNullDefaultUsed && string.IsNullOrEmpty(result))
        {
            return null;
        }

        return result;
    }

    // Substitutes all the expressions of the value.
    // resolvingKeys is the chain of the keys whose values are being formatted at the moment; it is used to detect cyclic references.
    // isStopped is set when a key is not found, which stops the substitution.
    private static string FormatExpressions(string value, IConfiguration configuration, ConfigurationFormatter configurationFormatter, List<string> resolvingKeys, ref bool isNullDefaultUsed, out bool isStopped)
    {
        // Created lazily and reused for every substitution pass.
        StringBuilder builder = null;
        bool isUnresolvedKeyFound = false;

        // Each pass resolves the innermost {expression}, so nested references are resolved from the inside out.
        while (!isUnresolvedKeyFound)
        {
            var (openIndex, closeIndex, isDefaultValueReference) = PairIndexes(value, '{', '}');
            if (openIndex == 0 && closeIndex == 0)
            {
                // No more expressions.
                break;
            }

            var expression = value.Substring(openIndex + 1, closeIndex - openIndex - 1);
            ParseExpression(expression, out var keyName, out var defaultValue, out var hasDefaultMarker);

            // A section reference {@Section} is not a key; it is resolved by the section formatter, so here it is kept as it is.
            bool isSectionReference = expression.Length > 0 && expression[0] == SectionReferencePrefix;
            var resolvedValue = isSectionReference ? null : KeyValue(keyName, configuration, configurationFormatter);

            if (resolvedValue != null && resolvedValue.IndexOf('{') >= 0)
            {
                // The resolved value has its own expressions, so it is formatted on its own.
                if (IsResolving(resolvingKeys, keyName))
                {
                    // The key is referenced from its own value, directly or not, e.g. A={A} or A={B}, B={A};
                    // it is treated as a key that is not found.
                    resolvedValue = null;
                }
                else
                {
                    resolvingKeys ??= new List<string>();
                    resolvingKeys.Add(keyName);
                    resolvedValue = FormatExpressions(resolvedValue, configuration, configurationFormatter, resolvingKeys, ref isNullDefaultUsed, out var isResolvedValueStopped);
                    resolvingKeys.RemoveAt(resolvingKeys.Count - 1);
                    isUnresolvedKeyFound = isResolvedValueStopped;
                }
            }

            // Rebuild the string: the text before the expression, its replacement, the text after the expression.
            builder ??= new StringBuilder(value.Length);
            builder.Clear();
            builder.Append(value, 0, openIndex);

            if (resolvedValue != null)
            {
                builder.Append(resolvedValue);
            }
            else if (hasDefaultMarker && !isSectionReference)
            {
                if (defaultValue == "null")
                {
                    // Nothing is appended; the whole result becomes null if the string ends up empty.
                    isNullDefaultUsed = true;
                }
                else
                {
                    builder.Append(defaultValue);
                }
            }
            else if (isDefaultValueReference && !isSectionReference)
            {
                // The expression is a default value of an outer expression; keep it as a plain default text.
                builder.Append('?').Append(expression).Append('?');
            }
            else
            {
                // The key is not found; keep the expression as it is and stop the substitution.
                builder.Append('{').Append(expression).Append('}');
                isUnresolvedKeyFound = true;
            }

            builder.Append(value, closeIndex + 1, value.Length - closeIndex - 1);
            value = builder.ToString();
        }

        isStopped = isUnresolvedKeyFound;
        return value;
    }

    private static bool IsResolving(List<string> resolvingKeys, string keyName)
    {
        if (resolvingKeys != null)
        {
            foreach (var resolvingKey in resolvingKeys)
            {
                // The configuration keys are case-insensitive.
                if (string.Equals(resolvingKey, keyName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private const char SectionReferencePrefix = '@';

    // Checks that the whole value is a single section reference expression, i.e. {@Section} or {@Section??DefaultSection}.
    private static bool IsSectionReference(string value)
    {
        if (value == null || value.Length < 4 || value[0] != '{' || value[1] != SectionReferencePrefix || value[value.Length - 1] != '}')
        {
            return false;
        }

        // The first brace has to be closed by the last one, otherwise it is e.g. {@Section}-{Key}.
        int depth = 0;
        for (int index = 0; index < value.Length; index++)
        {
            if (value[index] == '{')
            {
                depth++;
            }
            else if (value[index] == '}')
            {
                depth--;
                if (depth == 0)
                {
                    return index == value.Length - 1;
                }
            }
        }
        return false;
    }

    private static bool SectionExists(IConfigurationSection section)
    {
        return section.Value != null || section.GetChildren().Any();
    }

    // Finds the section that is referenced by {@Section??DefaultSection}; the nested expressions of the path are resolved first.
    // Returns null if neither the section nor the default section exists.
    private static IConfigurationSection FindReferencedSection(string reference, IConfiguration root, ConfigurationFormatter configurationFormatter)
    {
        var path = FormatValue(reference.Substring(2, reference.Length - 3), root, configurationFormatter);
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        ParseExpression(path, out var sectionPath, out var defaultSectionPath, out var hasDefaultMarker);

        var section = root.GetSection(sectionPath);
        if (SectionExists(section))
        {
            return section;
        }

        if (hasDefaultMarker && !string.IsNullOrWhiteSpace(defaultSectionPath))
        {
            section = root.GetSection(defaultSectionPath);
            if (SectionExists(section))
            {
                return section;
            }
        }
        return null;
    }

    /// <summary>
    /// Resolves the section reference <c>{@Section}</c> or <c>{@Section??DefaultSection}</c>, which is the value of the section.
    /// A chain of references is followed to the final section.
    /// </summary>
    /// <param name="section">The configuration section that might have a section reference as its value.</param>
    /// <param name="root">The configuration instance to look for the referenced sections.</param>
    /// <param name="configurationFormatter">The configuration formatter; optional.</param>
    /// <returns>
    /// The referenced section, or null if the value is not a section reference, the referenced section is not found, or the references are cyclic.
    /// </returns>
    internal static IConfigurationSection ResolveSectionReference(IConfigurationSection section, IConfiguration root, ConfigurationFormatter configurationFormatter)
    {
        var value = section.Value;
        if (!IsSectionReference(value))
        {
            return null;
        }

        var visitedPaths = new List<string> { section.Path };
        while (true)
        {
            var target = FindReferencedSection(value, root, configurationFormatter);
            if (target == null || visitedPaths.Exists(path => string.Equals(path, target.Path, StringComparison.OrdinalIgnoreCase)))
            {
                return null;
            }

            value = target.Value;
            if (!IsSectionReference(value))
            {
                return target;
            }
            visitedPaths.Add(target.Path);
        }
    }

    // Splits the expression "Key??Default" into the key name and the default value.
    // Empty parts are ignored, so "??Key", "Key??" and "Key????" are all the "Key" with the "??" marker.
    private static void ParseExpression(string expression, out string keyName, out string defaultValue, out bool hasDefaultMarker)
    {
        const string DefaultMarker = "??";

        keyName = expression;
        defaultValue = string.Empty;
        hasDefaultMarker = expression.IndexOf(DefaultMarker, StringComparison.Ordinal) >= 0;
        if (!hasDefaultMarker)
        {
            return;
        }

        string firstPart = null;
        string secondPart = null;
        int partStart = 0;

        // Walk over the "??" separated parts without allocating an array; only the first two non-empty parts matter.
        while (secondPart == null && partStart <= expression.Length)
        {
            int markerIndex = expression.IndexOf(DefaultMarker, partStart, StringComparison.Ordinal);
            int partEnd = markerIndex < 0 ? expression.Length : markerIndex;
            if (partEnd > partStart)
            {
                var part = expression.Substring(partStart, partEnd - partStart);
                if (firstPart == null)
                {
                    firstPart = part;
                }
                else
                {
                    secondPart = part;
                }
            }
            if (markerIndex < 0)
            {
                break;
            }
            partStart = markerIndex + DefaultMarker.Length;
        }

        // The first part is the key, the second one is the default value.
        // If there are no non-empty parts, e.g. "??", the whole expression is used as the key.
        if (firstPart != null)
        {
            keyName = firstPart;
            defaultValue = secondPart ?? string.Empty;
        }
    }

    /// <summary>
    /// Extension members for <see cref="IConfigurationRoot"/>.
    /// </summary>
    /// <param name="root">The root configuration instance.</param>
    extension(IConfigurationRoot root)
    {
        /// <summary>
        /// Gets a list of all configuration keys, including the keys with empty values.
        /// </summary>
        /// <param name="configurationFormatter">The configuration formatter; optional. If set, the keys will be cached in it.</param>
        /// <returns>List of all keys.</returns>
        public List<string> AllConfigurationKeys(ConfigurationFormatter configurationFormatter = null)
        {
            (string Value, IConfigurationProvider Provider) GetValueAndProvider(IConfigurationRoot rootF, string key)
            {
                foreach (IConfigurationProvider provider in rootF.Providers.Reverse())
                {
                    var probe = provider.TryGet(key, out string value);
                    if (probe || value != null)
                    {
                        return (value, provider);
                    }
                }
                return (null, null);
            }
            void RecurseChildren(HashSet<string> keysF, IEnumerable<IConfigurationSection> children, string rootPath)
            {
                foreach (IConfigurationSection child in children)
                {
                    (string Value, IConfigurationProvider Provider) = GetValueAndProvider(root, child.Path);
                    if (Provider != null)
                    {
                        if (string.IsNullOrEmpty(rootPath))
                        {
                            keysF.Add(child.Key);
                        }
                        else
                        {
                            keysF.Add(rootPath + ":" + child.Key);
                        }
                    }
                    RecurseChildren(keysF, child.GetChildren(), child.Path);
                }
            }

            HashSet<string> keys;
            if (configurationFormatter != null)
            {
                keys = configurationFormatter.ConfigurationHashKeys ?? new HashSet<string>();
                if (configurationFormatter.ConfigurationHashKeys == null)
                {
                    configurationFormatter.ConfigurationHashKeys = keys;
                }
                else
                {
                    return keys.ToList();
                }
            }
            else
            {
                keys = new HashSet<string>();
            }

            RecurseChildren(keys, root.GetChildren(), "");
            return keys.ToList();
        }

        /// <summary>
        /// Verifies that the key exists, even if its value is an empty string. The key comparison is case-insensitive.
        /// </summary>
        /// <param name="complexKey">The probed key.</param>
        /// <param name="configurationFormatter">The configuration formatter; optional. If set, the keys will be cached in it.</param>
        /// <returns>True if the key exists.</returns>
        public bool ContainsComplexKey(string complexKey, ConfigurationFormatter configurationFormatter = null)
        {
            var list = root.AllConfigurationKeys(configurationFormatter);
            return list.Any(k => k.ToLower() == complexKey.ToLower());
        }
    }

    // Resolves the key from the configuration; an existing key with an empty value is resolved as an empty string.
    private static string KeyValue(string keyName, IConfiguration configuration = null, ConfigurationFormatter configurationFormatter = null)
    {
        string result = null;

        if (configuration != null)
        {
            result = configuration[keyName];
            if (result == null && configuration as IConfigurationRoot != null)
            {
                if (((IConfigurationRoot)configuration).ContainsComplexKey(keyName, configurationFormatter))
                {
                    result = string.Empty;
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Finds the first innermost pair of the matching brackets.
    /// </summary>
    /// <param name="format">The string to search.</param>
    /// <param name="left">The opening bracket.</param>
    /// <param name="right">The closing bracket.</param>
    /// <returns>
    /// The indexes of the opening and closing brackets, and true if the opening bracket is preceded by '??'.
    /// If no pair is found, (0, 0, false).
    /// </returns>
    public static (int open, int close, bool altValue) PairIndexes(string format, char left, char right)
    {
        // The first closing bracket always pairs with the last opening bracket before it, so no stack is needed.
        int lastOpenIndex = -1;
        for (int index = 0; index < format.Length; index++)
        {
            char current = format[index];
            if (current == left)
            {
                lastOpenIndex = index;
            }
            else if (current == right)
            {
                if (lastOpenIndex < 0)
                {
                    // A closing bracket without an opening one.
                    break;
                }
                bool isPrecededByDefaultMarker = lastOpenIndex >= 2 && format[lastOpenIndex - 1] == '?' && format[lastOpenIndex - 2] == '?';
                return (lastOpenIndex, index, isPrecededByDefaultMarker);
            }
        }
        return (0, 0, false);
    }
}
