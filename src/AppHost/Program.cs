var builder = DistributedApplication.CreateBuilder(args);

var mysql = builder.AddMySql("sqlsvr2d6")
                   //.WithPhpMyAdmin()
                   .WithLifetime(ContainerLifetime.Persistent);

var db2d6 = mysql.AddDatabase("db2d6");

mysql.WithInitFiles("../../database/scripts");

var dab = builder.AddDataAPIBuilder("dab", ["../../database/dab-config.json"])
                                .WithImageTag("1.6.77") // DAB 2.x health check does not support MySQL
                                .WithReference(db2d6)
                                .WithEnvironment(context =>
                                {
                                        context.EnvironmentVariables["ConnectionStrings__db2d6"] =
                                                $"Server={mysql.Resource.Name};User ID=root;Password={mysql.Resource.PasswordParameter.GetValueAsync(System.Threading.CancellationToken.None).GetAwaiter().GetResult()};Database=db2d6";
                                })
                                .WaitFor(db2d6);

builder.AddDotnetProject("webapp", "../2d6-dungeon-web-client/2d6-dungeon-web-client.csproj")
        .WaitFor(dab)
        .WithReference(dab)
        .WithExternalHttpEndpoints();

builder.Build().Run();
