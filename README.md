## DotNetCore Generic Configuration

**DotNetCore.Configuration.Formatter** creates a new configuration values by substituting IConfiguration Keys with Values from other IConfiguration Keys.

It is used in addtion to [**Microsoft.Extensions.Configuration**](https://docs.microsoft.com/en-us/aspnet/core/fundamentals/configuration/?view=aspnetcore-6.0)
for providing generic configuration values based on simple "annotation format".

Annotations '**\{...\}**' in the **value** refer to other key elements in the IConfiguration data structure.
It allows to application configuration values to be resloved (renderd) with using key values of other configuration sections and configuration providers.

### Nuget.org

- Nuget package [DotNetCore.Configuration.Formatter](https://www.nuget.org/packages/DotNetCore.Configuration.Formatter/)


# Version: 11.0.10x
**New**
- **\{@Section\}** - section reference. A configuration value that is entirely a section reference makes the section an alias of the referenced section; see [Section references](#section-references).

**Breaking changes**
- Removed the **SectionList** and **KeyValues** properties from **ConfigurationFormatter** and **ConfigurationSectionFormatter**.
- **ApplyConfigurationFormatter**, **FormatKeyValue** and **FormatValue** no longer accept the **sectionSearchList** and **keyValueMap** parameters; keys are resolved from the configuration only.
- **FormatString** now formats a string with an **IConfiguration** instead of a key value map.
- Removed the obsolete **UseFormater** and **UseSectionFormater** methods; use **ApplyConfigurationFormatter** instead.

# Version: 10.0.x
**.Net Core App support**
- Supports: **net 10.0**, **netstandard2.0**
- Azure Function Support via **ResolveAllKeyValues**
- **ResolveKeyValue** - Format/resolve a key reference value and replace it in the configuration. 
- **ResolveAllKeyValues** - Format/resolve all key reference values and replace them in the configuration. 
- **AllConfigurationKeys** - Get all keys from the configuration.
- **\{Key??}** - empty string feature.
- **\{Key??null}** - null feature. 

## Annotation format syntax

|  Annotation   | Definition  |
-----------------------------------------------   | ---  |
 **\{ Key }**  |  If the **Key**  reference will be resolved; it will be replaced with a **value**. If **\{Key}** is not found, it will not be replaced and recursive references substitution will be cancelled,i.e JSON frendly.
 **\{{{Key3}Key2}Key1}**   |  Supports complex and multiply recursive references substitution, it will be replaced with a final constructed reference **value**.
 **\{Key??DefaultValue}**   | If the **Key** reference will not be resolved in it will be replaced with the **Default**.
 **\{Key??\{DefaultKey}}** | If the **Key** reference will not be resolved in it will be replaced with the **DefaultKey** value.
  **\{Key??}**   | If the **Key** reference will not be resolved in it will be replaced with the **string.Empty**.
 **\{Key??null}**   | If the **Key** reference will not be resolved in it will be replaced with **null**.
 **\{@Section}**   | The section reference. If the whole **value** is the section reference, the configuration section becomes an alias of the referenced **Section**: its **value**, keys and sub-sections are those of the referenced section.
 **\{@Section??DefaultSection}**   | If the **Section** doesn't exist, the **DefaultSection** will be used. If neither exists, or the references are cyclic, the value is kept as it is.
 **\{@Sections:\{Key??loc}}**   | The path of the section can have nested annotations.
  


## How to use 

### Lets define the ApplicationConfiguration class:

``` CSharp

public class ApplicationConfiguration 
{
     public bool IsDocker {get; set;}
     public string RunLocation {get; set;}
     public string BusConnection {get; set;}
     public string DbConnection {get; set;}
     public string CosmosDbConnection {get; set;}
}
```

### Lets define the typical use cases:
 - We want that all values will have deffernt settings for different environments;
 - Environment will be defined by external environment variable 
     - host_env = [dev|uat...] with default value **loc**

### Define the generic appsettings.json:

``` JSON 
{
  ApplicationConfiguration:{
     "IsDocker": "{DOTNET_RUNNING_IN_CONTAINER??false}",
     "RunLocation":"{host_env??loc}"
     "BusConnection":"{secret:{host_env??loc}:BusConnection}"
     "DbConnection":"{secret:{host_env??loc}:DbConnection}",
     "CosmosDbConnection":"{secret:{host_env??loc}:CosmosDbConnection}"
  }
}
```

### Define the secrets.json file, or use [DotNetCore.Azure.Configuration.KvSecrets](https://www.nuget.org/packages/DotNetCore.Azure.Configuration.KvSecrets), or write own secret configuration provider.

Where you define you secrets
``` JSON
{
    "secret:loc:BusConnection":"... azure bus endpoint ... ... "
    "secret:loc:DbConnection":"... sql connection string ... ... "
    "secret:loc:CosmosDbConnection":"... mongo db connection string ... ... "

    "secret:dev:BusConnection":"... azure bus endpoint ... ... "
    "secret:dev:DbConnection":"... sql connection string ... ... "
    "secret:dev:CosmosDbConnection":"... mongo db connection string ... ... "

    "secret:uat:BusConnection":"... azure bus endpoint ... ... "
    "secret:uat:DbConnection":"... sql connection string ... ... "
    "secret:uat:CosmosDbConnection":"... mongo db connection string ... ... "
}
```

### In the Program.cs

Add you secrets into Configuration  

``` CSharp
  // Adds secrets.json.
  builder.Configuration.AddJsonFile("secrets.json");

  // Or;
  // Adds Azure Key Valt configuration provider.
  builder.Configuration.AddAzureKeyVault(....);

  // Or;
  // Adds your own configuration provider.
  builder.Configuration.AddMySecretsProvider(....);
```

Get generic app configuration rendered by "host_env" 

``` CSharp
     var applicationConfig = builder.Configuration.ApplyConfigurationFormatter()
     .GetSection(nameof(ApplicationConfiguration))
     .Get<ApplicationConfiguration>();
     builder.Services.AddSingleton(applicationConfig);
  ```

or with **shorthand** 

``` CSharp

     var applicationConfig = builder.Configuration.GetTypeNameFormatted<ApplicationConfiguration>();
     builder.Services.AddSingleton(applicationConfig);
```


## Section references

The section reference **\{@Section}** is resolved by the configuration formatter when a configuration section is read through it
(**ApplyConfigurationFormatter**, **GetFormatted**, **GetTypeNameFormatted**).

``` JSON
{
  "host_env": "dev",
  "Domain": "example.com",

  "Servers": {
    "loc":    { "Host": "localhost", "Port": 5000 },
    "dev":    { "Host": "dev-host",  "Port": 6000 },
    "Common": { "Host": "{Domain}",   "Port": 443 }
  },

  "ApiUrl": "https://{Servers:dev:Host}:{Servers:dev:Port}/api",

  "App": {
    "Primary": "{@Servers:{host_env??loc}}",
    "Backup":  "{@Servers:uat??Servers:loc}",
    "Alias":   "{@App:Primary}",
    "Shared":  "{@Servers:Common}",
    "Missing": "{@Servers:none}"
  }
}
```

The section keys are written with the **:** separator, the same as in **IConfiguration**.
A key reference uses the key of a value, e.g. **\{Servers:dev:Host}**; a section reference uses the key of a section and starts with **@**, e.g. **\{@Servers:dev}**.

| Configuration | Result |
| --- | --- |
| **ApiUrl** | **https://dev-host:6000/api** - the key references use the section keys. |
| **App:Primary** | The section **Servers:dev** because **host_env** is **dev**; it is **Servers:loc** if **host_env** is not defined. |
| **App:Backup** | The section **Servers:loc** because **Servers:uat** doesn't exist. |
| **App:Alias** | The section **Servers:dev**; the reference to **App:Primary** is followed to the final section. |
| **App:Shared** | The section **Servers:Common**; its **Host** is **example.com** because the values are formatted. |
| **App:Missing** | Not resolved; the value stays **\{@Servers:none}** and the section has no children. |

``` CSharp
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
}
```

Bind the sections:

``` CSharp
    var app = configuration.GetFormatted<AppSettings>("App");

    // app.Primary.Host == "dev-host",   app.Primary.Port == 6000
    // app.Backup.Host  == "localhost",  app.Backup.Port  == 5000
    // app.Alias.Host   == "dev-host",   app.Alias.Port   == 6000
    // app.Shared.Host  == "example.com", app.Shared.Port  == 443
```

Or read the sections directly through the formatter:

``` CSharp
    var formatter = configuration.ApplyConfigurationFormatter();

    var primary = formatter.GetSection("App:Primary");
    var host = primary["Host"];                       // "dev-host"
    var port = primary.GetSection("Port").Value;      // "6000"
    var keys = primary.GetChildren().Select(c => c.Key); // "Host", "Port"

    var shared = formatter.GetSection("App:Shared");
    var sharedHost = shared["Host"];                  // "example.com"

    var apiUrl = formatter["ApiUrl"];                 // "https://dev-host:6000/api"
```

- The referenced section is read with the formatting applied, so its values can have annotations too.
- A reference to another reference is followed to the final section.
- The section reference is not a key reference: a key named **@Section** is never resolved, and a section reference inside a longer value, e.g. **\{@Section}-\{Key}**, is kept as it is.
- The sections are resolved when they are read from the section; a path such as **App:Primary:Host** requested directly from the root formatter is not resolved.

## Azure Function Support

Some software used a dynamic IConfiguration in the code. In this case  "DotNetCore Configuration Templates" doesn't work.
For example it is Azure Functions. There added a special feature **ResolveKeyValue**.

``` CSharp
    var configuration = ... // Get IConfiguration
    var keyToResolve = "MyConfigurationKey".
    var isUpdated = configuration.ResolveKeyValue(keyToResolve);
```

Resolve all keys in a configuration.

``` CSharp
    var configuration = ... // Get IConfiguration
    var isUpdated = configuration.ResolveAllKeyValues();
```

## Tested with Azure Configuration Providers

- Can be used in conjunction with [DotNetCore Azure Configuration KeyVault Secrets](https://github.com/Wallsmedia/DotNetCore.Azure.Configuration.KvSecrets).
- Can be used in conjunction with [DotNetCore Azure Configuration KeyVault Certificates](https://github.com/Wallsmedia/DotNetCore.Azure.Configuration.KvCertificates)
