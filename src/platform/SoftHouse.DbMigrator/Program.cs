using SoftHouse.DbMigrator;

return args is [FirstOrganizationCommand.Name, .. var rest]
    ? await FirstOrganizationCommand.RunAsync(rest, Console.Out, Console.Error)
    : await Migrator.RunAsync(args);
