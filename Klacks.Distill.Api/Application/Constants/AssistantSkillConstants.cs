// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Rules and wording shared by the assistant skill core: the shape of a skill name, the date format of a date parameter, the
/// JSON-schema words of a skill's function description and the fixed texts of a parameter refusal. The refusal texts name the
/// parameter and the expected type only; they never carry the received value.
/// </summary>

namespace Klacks.Distill.Api.Application.Constants;

public static class AssistantSkillConstants
{
    public const string NamePattern = "^[a-z][a-z0-9_]{2,40}$";

    public const string IsoDateFormat = "yyyy-MM-dd";

    public const string SchemaTypeKey = "type";

    public const string SchemaDescriptionKey = "description";

    public const string SchemaEnumKey = "enum";

    public const string SchemaFormatKey = "format";

    public const string SchemaFormatDate = "date";

    public const string SchemaTypeString = "string";

    public const string SchemaTypeInteger = "integer";

    public const string SchemaTypeBoolean = "boolean";

    public const string SchemaTypeArray = "array";

    public const string SchemaItemsKey = "items";

    public const string SchemaMinItemsKey = "minItems";

    public const string SchemaMaxItemsKey = "maxItems";

    public const string SchemaTypeObject = "object";

    public const string SchemaPropertiesKey = "properties";

    public const string SchemaRequiredKey = "required";

    public const string SchemaAdditionalPropertiesKey = "additionalProperties";

    public const string RequiredFormat = "Parameter '{0}' is required.";

    public const string MustBeFormat = "Parameter '{0}' must be {1}.";

    public const string ExpectedText = "a text";

    public const string ExpectedInteger = "an integer (for example 5)";

    public const string ExpectedBoolean = "a boolean (true or false)";

    public const string ExpectedDate = "a date in the form yyyy-MM-dd";

    public const string ExpectedIdList = "a list of 1 to 20 note ids";

    public const string ExpectedOneOfFormat = "one of: {0}";

    public const string ExpectedEnumFallback = "a listed value";

    public const string EnumSeparator = ", ";
}
