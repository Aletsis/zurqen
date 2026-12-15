using Zurqen.Worker;

return await HostDelWorker.EjecutarAsync(args, Console.Error, CancellationToken.None);
