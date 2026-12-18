namespace Zurqen.Compartido.Dominio;

/// <summary>
/// Un secreto como se guarda en la base (RNF-SEG-03; S2, D5): cifrado con su propia llave de datos, que a su vez va
/// cifrada con la llave maestra. Solo <c>ICifradorDeSecretos</c> lo abre.
/// </summary>
/// <param name="VersionDeLlave">Versión de la llave maestra con la que se cifró, para poder cambiarla.</param>
/// <param name="Sobre">La llave de datos cifrada y el contenido cifrado.</param>
public sealed record SecretoCifrado(int VersionDeLlave, byte[] Sobre);
