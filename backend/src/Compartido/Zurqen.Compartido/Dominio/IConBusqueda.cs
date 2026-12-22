namespace Zurqen.Compartido.Dominio;

/// <summary>Una entidad que se busca por texto, como un cliente, un producto o una clave del SAT.</summary>
public interface IConBusqueda
{
    /// <summary>Todo el texto en que se le busca, ya normalizado con <see cref="TextoDeBusqueda"/>.</summary>
    string Busqueda { get; }
}
