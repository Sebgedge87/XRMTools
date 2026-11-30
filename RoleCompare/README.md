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

### Add Roles

On the first two tabs, **Add Roles** grants the missing privileges to the role that lacks them, at the other role's level.

- It applies to the rows you've selected. If you haven't selected any rows, it applies to every row shown.
- It asks you to confirm first, and then compares the two roles again to check the result.
- It never removes privileges or lowers a level.
- Dataverse applies the change to the role in every business unit.
- It fails on managed roles, because Dataverse doesn't allow changes to them.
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
- Both roles must be in the same environment.
- The styling follows the FormusPro brand guidelines: Blue Azure leads, Magenta is an accent only, backgrounds are white, and the font is Aptos with Segoe UI as the fallback.
