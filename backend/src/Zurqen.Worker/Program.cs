using Zurqen.Compartido.Composicion;
using Zurqen.Nucleo;

var builder = Host.CreateApplicationBuilder(args);

// El host solo compone módulos: cada uno registra sus servicios. El Worker no publica rutas.
IModulo[] modulos = [new ModuloNucleo()];
foreach (var modulo in modulos)
{
    modulo.RegistrarServicios(builder.Services, builder.Configuration);
}

using var host = builder.Build();

// Los argumentos que empiezan con guion son configuración (--environment, --ConnectionStrings:Zurqen=...).
// Los comandos de consola (crear-empresa-inicial, restablecer-contrasena) llegan en el PR 3 del S1.
var comando = args.FirstOrDefault(a => !a.StartsWith('-'));
if (comando is not null)
{
    Console.Error.WriteLine($"Comando desconocido: {comando}.");
    return 1;
}

await host.RunAsync();
return 0;
