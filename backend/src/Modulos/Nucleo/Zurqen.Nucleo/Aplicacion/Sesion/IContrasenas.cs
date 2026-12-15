using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Sesion;

/// <summary>Cifra y verifica contraseñas; nunca se guardan ni se registran en claro.</summary>
public interface IContrasenas
{
    string Cifrar(Usuario usuario, string contrasena);

    bool Verificar(Usuario usuario, string contrasena);
}

/// <summary>Genera contraseñas temporales que ZURQEN entrega al dar de alta o restablecer.</summary>
public interface IGeneradorDeContrasenas
{
    string Generar();
}
