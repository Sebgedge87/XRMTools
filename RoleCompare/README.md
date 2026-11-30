# D365 Security Role Compare

An XrmToolBox plugin that compares two Dataverse security roles and can grant one role the privileges it's missing from the other. It uses the connection already open in XrmToolBox, including its sign-in and MFA. It stores no credentials.

## Install

1. Close XrmToolBox.
2. Copy `release/D365.RoleCompare.dll` into the XrmToolBox Plugins folder, usually `%APPDATA%\MscrmTools\XrmToolBox\Plugins`.
3. If Windows blocks the file, right-click it, open **Properties** and select **Unblock**.
4. Start XrmToolBox and open **D365 Security Role Compare** from **Tools**.

## Use

1. Connect to an environment and select **Load roles**. Each role appears once. The plugin lists root roles only, not the copies Dataverse keeps in each business unit.
2. Pick the **Old role (A)** and the **New role (B)**, then select **Compare**.
3. Use the tabs to filter the results:
   - **Missing from new role:** privileges A has that B is missing or has at a lower level.
   - **Extra in new role:** privileges B has that A is missing or has at a lower level.
   - **All differences**
   - **Everything**
4. Optionally, select **Export** to save the results as CSV.

### Same or different environments

A and B use the main XrmToolBox connection by default, so both roles come from the same environment. To compare roles across environments, for example the old role in Production and the new role in Dev:

1. Select **change environment ▾** next to either picker.
2. Choose **Connect to another environment…** and sign in through the usual XrmToolBox connection dialog, including MFA. You can also pick a connection you've already added, or **Main connection** to go back.

Each picker's caption shows which environment it uses. Privileges are matched by name, because the IDs of custom-table privileges can differ between environments. A privilege whose table doesn't exist on one side shows **Not in this environment**. The Change column names B's environment, for example **Missing in PREPROD**. In one environment it says **Missing in new role**. The level columns are headed with each role's name and environment.

### Add Roles

On the first two tabs, **Add Roles** grants the missing privileges to the role that lacks them, at the other role's level.

- It applies to the rows you've selected. If you haven't selected any rows, it applies to every row shown.
- It asks you to confirm first, and then compares the two roles again to check the result.
- It never removes privileges or lowers a level.
- Dataverse applies the change to the role in every business unit.
- Across environments, it changes the role in the environment that role came from, and the confirmation names that environment. It skips privileges that don't exist there, usually because the table isn't deployed there, and lists how many it skipped.
- Managed roles are labelled **MANAGED** next to the role picker. Before it changes one, the plugin warns you that the change creates an unmanaged layer in this environment. That layer overrides later updates from the role's solution until someone removes it, and it isn't copied to other environments. If the solution has locked the role (not customizable), the plugin blocks the change.
- It writes to the connected environment. Test it in a development environment first.

## Build

On Windows, install Visual Studio 2022 with the .NET desktop development workload and the .NET Framework 4.8 targeting pack. Then run:

```
dotnet build RoleCompare/RoleCompare.csproj -c Release
```

The output is `RoleCompare/bin/Release/net48/D365.RoleCompare.dll`.

The project targets XrmToolBoxPackage 1.2025.10.74. It pins `MscrmTools.Xrm.Connection` 1.2025.9.64 because that package version needs it.

## Notes

- The plugin compares the privileges assigned to each role. It doesn't calculate a user's or team's effective permissions.
- The styling follows the FormusPro brand guidelines: Blue Azure leads, Magenta is an accent only, backgrounds are white, and the font is Aptos with Segoe UI as the fallback.

## Code analysis

`.github/workflows/sonarqube.yml` builds the plugin on Windows and runs the SonarScanner for .NET. It runs on pushes to `main`, on pull requests, and on demand.

Setup:

1. Import the repo into SonarQube Cloud. In the project's settings, turn off **Automatic Analysis**, because C# needs CI-based analysis.
2. Add a `SONAR_TOKEN` repository secret under **Settings → Secrets and variables → Actions**.
3. If your names differ from the defaults, set these repository variables:

   | Variable | Default |
   | --- | --- |
   | `SONAR_PROJECT_KEY` | `Sebgedge87_xrmtools` |
   | `SONAR_ORGANIZATION` | `sebgedge87` |
   | `SONAR_HOST_URL` | `https://sonarcloud.io`. Set it to your server's URL for SonarQube Server. |

