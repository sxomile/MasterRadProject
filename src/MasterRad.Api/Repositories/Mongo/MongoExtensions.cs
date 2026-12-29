using System.Linq.Expressions;
using MongoDB.Driver;

namespace MasterRad.Api.Repositories.Mongo;

public static class MongoExtensions
{
    public static bool IsDuplicateKey(this MongoWriteException exception) =>
        exception.WriteError?.Category == ServerErrorCategory.DuplicateKey;

    /// <summary>Sets a field, or removes it from the document when the new value is null.</summary>
    public static UpdateDefinition<TDocument> SetOrUnset<TDocument, TField>(
        this UpdateDefinitionBuilder<TDocument> update, Expression<Func<TDocument, TField>> field, TField value) =>
        value is null
            ? update.Unset(new ExpressionFieldDefinition<TDocument>(field))
            : update.Set(field, value);
}
