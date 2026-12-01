using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace SmartNutriTracker.Web.Modules.PerfilReportes.Services;

/// <summary>
/// Lee números decimales de formularios aceptando "45.5" y "45,5" sin depender de la cultura del servidor
/// (evita que "45.5" se interprete como 455 en culturas es-*).
/// </summary>
public class InvariantDoubleModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var valor = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (valor == ValueProviderResult.None) return Task.CompletedTask;

        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, valor);
        var texto = valor.FirstValue?.Trim();

        if (string.IsNullOrEmpty(texto))
        {
            bindingContext.Result = ModelBindingResult.Success(null);
            return Task.CompletedTask;
        }

        texto = texto.Replace(',', '.');
        if (double.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out var numero))
        {
            bindingContext.Result = ModelBindingResult.Success(numero);
        }
        else
        {
            bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, "Ingresa un número válido (ej. 45.5).");
        }

        return Task.CompletedTask;
    }
}
