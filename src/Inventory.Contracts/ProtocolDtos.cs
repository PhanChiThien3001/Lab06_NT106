using System.Text.Json;
using System.Text.Json.Serialization;

namespace Inventory.Contracts;

/// <summary>
/// Wire envelope duy nhất của Protocol v1: { v, type, id, replyTo, ok, payload, error }
/// </summary>
public sealed class WireEnvelope
{
    [JsonPropertyName("v")]
    public int V { get; set; } = ProtocolConstants.ProtocolVersion;

    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Id { get; set; }

    [JsonPropertyName("replyTo")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ReplyTo { get; set; }

    [JsonPropertyName("ok")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Ok { get; set; }

    [JsonPropertyName("payload")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Payload { get; set; }

    [JsonPropertyName("error")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WireError? Error { get; set; }
}

public sealed class WireError
{
    [JsonPropertyName("code")]
    public string Code { get; set; } = string.Empty;

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;

    [JsonPropertyName("retryable")]
    public bool Retryable { get; set; }
}

public sealed class ProductStateDto
{
    [JsonPropertyName("productId")]
    public long ProductId { get; set; }

    [JsonPropertyName("sku")]
    public string Sku { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("stockQty")]
    public int StockQty { get; set; }

    [JsonPropertyName("stockVersion")]
    public long StockVersion { get; set; }

    [JsonPropertyName("metaVersion")]
    public long MetaVersion { get; set; }

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; }

    [JsonPropertyName("updatedAt")]
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class DocumentLineDto
{
    [JsonPropertyName("lineNo")]
    public int LineNo { get; set; }

    [JsonPropertyName("sku")]
    public string Sku { get; set; } = string.Empty;

    [JsonPropertyName("productName")]
    public string ProductName { get; set; } = string.Empty;

    [JsonPropertyName("quantityDelta")]
    public int QuantityDelta { get; set; }
}

public sealed class DocumentStateDto
{
    [JsonPropertyName("documentId")]
    public Guid DocumentId { get; set; }

    [JsonPropertyName("documentNo")]
    public string DocumentNo { get; set; } = string.Empty;

    [JsonPropertyName("docType")]
    public string DocType { get; set; } = string.Empty;

    [JsonPropertyName("branchId")]
    public int BranchId { get; set; }

    [JsonPropertyName("branchCode")]
    public string BranchCode { get; set; } = string.Empty;

    [JsonPropertyName("operationId")]
    public Guid OperationId { get; set; }

    [JsonPropertyName("createdAtClient")]
    public DateTimeOffset CreatedAtClient { get; set; }

    [JsonPropertyName("receivedAt")]
    public DateTimeOffset ReceivedAt { get; set; }

    [JsonPropertyName("note")]
    public string? Note { get; set; }

    [JsonPropertyName("lines")]
    public List<DocumentLineDto> Lines { get; set; } = new();
}

public sealed class OperationWarningDto
{
    [JsonPropertyName("code")]
    public string Code { get; set; } = string.Empty;

    [JsonPropertyName("sku")]
    public string Sku { get; set; } = string.Empty;

    [JsonPropertyName("stockQty")]
    public int StockQty { get; set; }
}

public sealed class OperationRejectDto
{
    [JsonPropertyName("code")]
    public string Code { get; set; } = string.Empty;

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;
}

public sealed class ConflictInfoDto
{
    [JsonPropertyName("conflictId")]
    public Guid ConflictId { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("field")]
    public string Field { get; set; } = "name";

    [JsonPropertyName("sku")]
    public string Sku { get; set; } = string.Empty;

    [JsonPropertyName("baseVersion")]
    public long BaseVersion { get; set; }

    [JsonPropertyName("baseValue")]
    public string BaseValue { get; set; } = string.Empty;

    [JsonPropertyName("localValue")]
    public string LocalValue { get; set; } = string.Empty;

    [JsonPropertyName("serverValue")]
    public string ServerValue { get; set; } = string.Empty;

    [JsonPropertyName("serverVersion")]
    public long ServerVersion { get; set; }

    [JsonPropertyName("serverUpdatedAt")]
    public DateTimeOffset ServerUpdatedAt { get; set; }

    [JsonPropertyName("detectedAt")]
    public DateTimeOffset DetectedAt { get; set; }
}

public sealed class OperationResultDto
{
    [JsonPropertyName("operationId")]
    public Guid OperationId { get; set; }

    [JsonPropertyName("outcome")]
    public string Outcome { get; set; } = string.Empty;

    [JsonPropertyName("duplicate")]
    public bool Duplicate { get; set; }

    [JsonPropertyName("processedAt")]
    public DateTimeOffset? ProcessedAt { get; set; }

    [JsonPropertyName("documentId")]
    public Guid? DocumentId { get; set; }

    [JsonPropertyName("firstSeq")]
    public long? FirstSeq { get; set; }

    [JsonPropertyName("lastSeq")]
    public long? LastSeq { get; set; }

    [JsonPropertyName("products")]
    public List<ProductStateDto> Products { get; set; } = new();

    [JsonPropertyName("warnings")]
    public List<OperationWarningDto> Warnings { get; set; } = new();

    [JsonPropertyName("reject")]
    public OperationRejectDto? Reject { get; set; }

    [JsonPropertyName("conflict")]
    public ConflictInfoDto? Conflict { get; set; }
}
