# List search and filters

The Payments filter UI is the shared presentation standard. Razor tag helpers in
`TagHelpers/ListFilterTagHelpers.cs` provide the layout and controls:

- `list-filter-panel` on a `section` or GET `form`: standalone card and page spacing.
- `list-filter-grid` on a `div`: padded, four-column desktop grid, two columns on small screens, one on mobile.
- `list-filter-field="Label"` on an `input` or `select`: visible wrapping label and standard input styling. Do not add an outer label.
- `list-filter-actions` on a `div`: aligned, wrapping action group.
- `list-filter-button="clear"` or `"submit"` on a button or link: shared action styling.

Keep names, values, option lists, selected states, IDs, validation attributes and
JavaScript data attributes on the native controls. These helpers only render
presentation; each page retains its existing filtering and submission behavior.
For simple `q` searches, reuse `Views/Shared/Components/UI/_ListSearch.cshtml`.
Its clear link preserves contextual query parameters and resets pagination.

Payments uses the same grid inside its workflow card without another panel.
Tailwind scans the tag helper sources; rebuild CSS after changing their classes.

Use `_ExportExcel.cshtml` with `true` inside a GET filter form to submit its
current fields to `ExportExcel`, or with `false` for a link that preserves the
applied query filters. Export queries explicitly disable pagination and reuse
the list projection. `ListExcelExport` maps list columns to the existing XLSX
writer; text cells remain literal text and amount cells remain numeric.
