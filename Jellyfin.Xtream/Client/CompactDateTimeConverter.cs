// Copyright (C) 2022  Kevin Jilissen
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <https://www.gnu.org/licenses/>.

using System;
using System.Globalization;
using Newtonsoft.Json;

namespace Jellyfin.Xtream.Client;

/// <summary>
/// Converts compact datetime format (YYYYMMDDHHmmss) to DateTime.
/// Handles both compact format and standard ISO 8601 formats.
/// </summary>
public class CompactDateTimeConverter : JsonConverter
{
    /// <inheritdoc />
    public override bool CanConvert(Type objectType)
    {
        return objectType == typeof(DateTime) || objectType == typeof(DateTime?);
    }

    /// <inheritdoc />
    public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
    {
        if (reader.Value == null)
        {
            return objectType == typeof(DateTime?) ? null : default(DateTime);
        }

        string value = reader.Value.ToString() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(value))
        {
            return objectType == typeof(DateTime?) ? null : default(DateTime);
        }

        // Try compact format: YYYYMMDDHHmmss (e.g., "20251218123000")
        if (value.Length == 14 && DateTime.TryParseExact(
            value,
            "yyyyMMddHHmmss",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out DateTime compactResult))
        {
            return compactResult;
        }

        // Try standard ISO 8601 and other common formats
        if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime standardResult))
        {
            return standardResult;
        }

        // If all parsing fails, throw with helpful error message
        throw new JsonSerializationException(
            $"Unable to parse datetime '{value}'. Expected format: YYYYMMDDHHmmss or ISO 8601.");
    }

    /// <inheritdoc />
    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        if (value == null)
        {
            writer.WriteNull();
            return;
        }

        DateTime dateTime = (DateTime)value;
        // Write in compact format: YYYYMMDDHHmmss
        writer.WriteValue(dateTime.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture));
    }
}
