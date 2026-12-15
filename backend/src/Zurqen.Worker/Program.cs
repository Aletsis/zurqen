using Zurqen.Worker;

return await HostDelWorker.EjecutarAsync(args, Console.Out, Console.Error, CancellationToken.None);
