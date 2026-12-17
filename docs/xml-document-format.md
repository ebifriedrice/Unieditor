# Unieditor XML Document Format

Unieditor stores documents as native XML 1.0. The format is
human-readable, deterministic and lossless: built-in block types use semantic element names,
rich text is stored as explicit `<text>` run elements, typed attribute values keep their kind
across a round-trip, and unknown block types, unknown attributes and extension fields are
preserved without interpretation.

The format API lives in `Unieditor.Core.Documents`:

- `DocumentXml.Serialize(Document, BlockRegistry, bool indented = true)` returns the complete
  XML document string (including the XML declaration).
- `DocumentXml.Deserialize(string xml, BlockRegistry registry)` parses a document using the
  registry to decide which block types are text-capable.
- `DocumentXml.SerializeNode(Node, BlockRegistry, bool indented = true)` and
  `DocumentXml.DeserializeNode(string xml, BlockRegistry registry)` do the same for a single
  block element without the `<uneditor>` wrapper.
- `XmlValue` is the immutable typed value union used by `Attributes`, `TextDelta` inline
  attributes and `Node.ExtraFields`. `Attributes` exposes `GetString`, `GetBool`, `GetInt`,
  `GetLong`, `GetDouble`, `Get`, `Set`, `Remove`, `Merge`, `WithoutNulls` and `From`.
- `EditorViewModel.SaveDocumentXml(bool indented = true)` and
  `EditorViewModel.LoadDocumentXml(string xml)` persist editor state; the demo's **Open XML**
  and **Save XML** actions use `.xml` files, and rich clipboard payloads are compact XML.

## Document Structure

```xml
<?xml version="1.0" encoding="utf-8"?>
<uneditor version="1">
  <document>
    <page>
      <paragraph><text>Hello</text></paragraph>
    </page>
  </document>
</uneditor>
```

- The root element is `<uneditor version="1">`. The only supported version is `1`.
- `<uneditor>` contains exactly one `<document>` element.
- `<document>` contains exactly one block element. It is normally `<page>`, but any block
  element (including `<block type="...">`) is accepted so every `Document` root round-trips.
- Runtime node ids are not part of the format. An `id` XML attribute on a block element is
  ignored on input and never emitted on output.
- Comments and processing instructions are ignored by the parser. XML namespaces, DTDs and
  external entities are rejected. Any malformed structure raises `DocumentFormatException`
  with a descriptive message.

## Block Elements

Built-in block types map to the following element names:

| Block type | XML element |
| --- | --- |
| `page` | `<page>` |
| `paragraph` | `<paragraph>` |
| `heading` | `<heading level="...">` |
| `todo_list` | `<todo-list checked="...">` |
| `bulleted_list` | `<bulleted-list>` |
| `numbered_list` | `<numbered-list>` |
| `quote` | `<quote>` |
| `divider` | `<divider/>` |
| `image` | `<image ...>` |
| `file` | `<file ...>` |
| `table` | `<table ...>` |
| `table/cell` | `<cell ...>` |
| `code` | `<code language="...">` |
| `math` | `<math latex="..."/>` |
| `callout` | `<callout icon="..." bg_color="...">` |
| `column_list` | `<column-list>` |
| `column` | `<column>` |
| `bookmark` | `<bookmark ...>` |
| `video` | `<video ...>` |
| `pdf` | `<pdf ...>` |
| anything else | `<block type="custom/type">` |

Node attributes (`Attributes`) are serialized as XML attributes on the block element using the
typed lexical form described below. Attribute names are the document attribute keys, so
`align="left"`, `level="2"`, `checked="true"`, `language="csharp"`, `latex="x^2"`, `colsLen="3"`,
`rowsLen="3"`, `rowPosition="0"`, `columnWidths="[0.5, 0.5]"` and `contenteditable="false"` work
exactly as expected.

XML attribute names must be valid non-namespaced names that do not start with `xml`. Node
attributes whose keys cannot be used as XML attribute names, plus keys that collide with
structural names (`type` on `<block>` and `id` on any block element), are stored as empty
metadata children:

```xml
<paragraph>
  <attribute name="bad key" value="rated"/>
  <text>Hello</text>
</paragraph>
```

Unknown top-level node fields (`Node.ExtraFields`) are stored as `<extension>` children:

```xml
<image url="https://example.com/image.png">
  <extension name="extraNodeField" value="{note: kept}"/>
</image>
```

Extension values may be `null` (`value="null"`), and any unknown block type—including a root
block element—round-trips as `<block type="the/type">` with its attributes, text, extension
fields and child blocks intact.

## Rich Text Runs

A node's `TextDelta` is stored as a sequence of `<text>` run elements in document order:

```xml
<paragraph align="left">
  <text>Welcome to </text>
  <text bold="true" font_color="#2F80ED">Unieditor</text>
  <text> with a </text>
  <text href="https://example.com/docs" underline="true">link</text>
</paragraph>
```

- Every `<text>` element is one insert operation. Inline attributes are XML attributes on the
  `<text>` element (typed values and escaping rules apply). Inline attribute keys that are not
  valid XML attribute names are stored as `<attribute name="..." value="..."/>` children placed
  before the run content.
- Text content inside `<text>` is retained byte-for-byte for all characters XML 1.0 can carry.
  Whitespace, leading/trailing spaces, tabs, newlines, `<`, `>`, `&`, `"`, `'`, `]]>` and
  surrogate-pair Unicode characters are escaped and restored exactly. Indentation and line
  breaks **between** child elements of a block are formatting only and are never added to run
  text; only whitespace inside `<text>` is text.
- XML 1.0 cannot represent carriage returns directly (they are normalized) or certain control
  characters and lone UTF-16 surrogates. These characters are encoded as empty `<char>` elements
  carrying a four-digit hexadecimal UTF-16 code unit:

  ```xml
  <text>line1<char code="000D"/>line2<char code="0001"/>end</text>
  ```

- A registered text-capable block without `<text>` elements loads with `TextDelta.Empty`.
  Non-text and unknown blocks without `<text>` elements load with no delta (`null`). A node that
  explicitly carries `TextDelta.Empty` but is not text-capable in the registry is written with an
  empty `<text/>` marker so the distinction survives a round-trip.
- Only insert-only deltas can be stored as document content. Retain/delete operations belong to
  editing transitions; serializing a node with a non-insert-only delta raises
  `DocumentFormatException`.

## Typed Attribute Values

XML attributes are textual, so `XmlValue` defines a small deterministic typed lexical form used
for every node attribute, inline attribute and extension value:

| Kind | Lexical form | Examples |
| --- | --- | --- |
| Text | bare text, or a double-quoted string with escapes | `left`, `"14"`, `"true"`, `"a,b"` |
| Boolean | `true` / `false` | `checked="true"` |
| Integer | optional sign and decimal digits (64-bit) | `level="2"`, `offset="-3"` |
| Floating point | decimal with `.`/exponent, or `NaN`, `Infinity`, `-Infinity` | `width="320.5"`, `ratio="1.0"` |
| List | `[value, value, ...]` | `columnWidths="[0.5, 0.5]"` |
| Object | `{key: value, ...}` with deterministic sorted keys | `customMeta="{filters: [none], source: upload}"` |
| Null | `null` (inside lists/objects or extension values) | `{value: null}` |

Strings are written bare when that is unambiguous. A string is quoted when it would otherwise
parse as another kind, contains characters that cannot appear literally in an XML attribute, or
appears inside a list/object where it contains structural characters or whitespace. Quoted
strings use backslash escapes `\"`, `\\`, `\n`, `\r`, `\t` and `\uXXXX` (four hexadecimal UTF-16
code units). This keeps the common cases readable:

```xml
<paragraph align="left" customBlockMeta="{tags: [intro, welcome], version: 2}" extraArray="[1, 2, {nested: true}]">
  <text font_size="&quot;14&quot;">text</text>
</paragraph>
```

Here `font_size` is the two-character text value `14` (quoted inside the typed literal), while
`level="2"` is an integer and `align="left"` is text. `XmlValue.Parse` and `XmlValue.ToXmlString`
expose the same lexical form in code; `XmlValue.From`/implicit conversions build values from CLR
primitives.

## Determinism, Indentation and Encoding

- Serialization always starts with `<?xml version="1.0" encoding="utf-8"?>` and uses UTF-8 text.
- Node XML attributes and metadata children are sorted by ordinal key; extension children are
  sorted by name; object literal members are sorted by key. Text runs and child blocks keep
  document order.
- `indented: true` (the default) uses two-space indentation with LF line endings and puts each
  block/metadata/text element on its own line. `indented: false` emits a single compact line;
  clipboard payloads use the compact form.
- Parsing accepts both compact and hand-formatted XML, ignores formatting whitespace between
  block children, accepts CDATA sections as text, and produces the same model for both.
  Serializing that model again is idempotent and deterministic.

## Example

```xml
<?xml version="1.0" encoding="utf-8"?>
<uneditor version="1">
  <document>
    <page cover="violet" icon="📔" title="Welcome to Unieditor">
      <heading level="2">
        <text>Text and formatting</text>
      </heading>
      <paragraph align="left" contenteditable="false" customBlockMeta="{tags: [intro], version: 2}">
        <text>Build documents with </text>
        <text bold="true" font_color="#2F80ED">bold</text>
        <text> and a </text>
        <text href="https://example.com/docs" underline="true">link</text>
        <text>.</text>
      </paragraph>
      <code language="csharp">
        <text>var blocks = new[] { "code", "callout" };</text>
      </code>
      <table colDefaultWidth="160.0" colsLen="2" columnWidths="[0.5, 0.5]" headerRow="true" rowsLen="2">
        <cell colPosition="0" rowPosition="0">
          <paragraph>
            <text>Feature</text>
          </paragraph>
        </cell>
        <cell colPosition="1" rowPosition="0">
          <paragraph>
            <text>Status</text>
          </paragraph>
        </cell>
        <cell colPosition="0" rowPosition="1">
          <paragraph>
            <text>Tables</text>
          </paragraph>
        </cell>
        <cell colPosition="1" rowPosition="1">
          <paragraph>
            <text bold="true">Ready</text>
          </paragraph>
        </cell>
      </table>
      <image align="center" file_name="image.png" file_size="1234" height="480" media_kind="image" mime_type="image/png" url="https://example.com/image.png" width="640">
        <extension name="extraNodeField" value="{note: kept}"/>
      </image>
      <file file_name="report.pdf" file_size="6789" media_kind="pdf" mime_type="application/pdf" url="/files/report.pdf"/>
      <block type="custom/widget" kind="badge">
        <text bold="true">Custom widget</text>
      </block>
    </page>
  </document>
</uneditor>
```

The example exercises page attributes, rich text marks and links, granular
`contenteditable`, code language, table dimensions/widths/header/cells, file and image
attachment metadata, extension storage and an unknown block type.
