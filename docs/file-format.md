# ListDisk output file format

Source: the Social Security Organization's own instructions, dated 1392/08/15,
<https://tamin.ir/file/file/8460>. Transcribed from the PDF on 2026-12-31.
The real ListDisk 2.7 program differs; see "What ListDisk 2.7 actually writes".

## General rules

- Workshop file: `DSKKAR00.DBF` or `DSKKAR00.TXT` (DBF preferred).
- Insured persons file: `DSKWOR00.DBF` or `DSKWOR00.TXT` (DBF preferred).
- Dates are Jalali without separators, e.g. `13920701`.
- Gender is the string `مرد` or `زن`.
- No leading/trailing spaces or line breaks in any field.
- `DSK_KIND` must be `0`.
- Character fields must not contain quotation marks, `<`, `>` or `&`
  (the PDF says "5 characters"; confirm which two quote characters it means).
- The document says the files' encoding must be "Unicode".

## DSKKAR00 (workshop, 23 fields)

| # | Field | Type | Max length | Meaning |
|---|---|---|---|---|
| 1 | DSK_ID | C | 10 | Workshop code |
| 2 | DSK_NAME | C | 100 | Workshop name |
| 3 | DSK_FARM | C | 100 | Employer name |
| 4 | DSK_ADRS | C | 100 | Workshop address |
| 5 | DSK_KIND | N | 1 | List type |
| 6 | DSK_YY | N | 2 | Year |
| 7 | DSK_MM | N | 2 | Month |
| 8 | DSK_LISTNO | C | 12 | List number |
| 9 | DSK_DISC | C | 100 | List description |
| 10 | DSK_NUM | N | 5 | Number of employees |
| 11 | DSK_TDD | N | 6 | Total days worked |
| 12 | DSK_TROOZ | N | 12 | Total daily wages |
| 13 | DSK_TMAH | N | 12 | Total monthly wages |
| 14 | DSK_TMAZ | N | 12 | Total insurable monthly benefits |
| 15 | DSK_TMASH | N | 12 | Total insurable wages and benefits |
| 16 | DSK_TTOTL | N | 12 | Grand total (insurable and non-insurable) |
| 17 | DSK_TBIME | N | 12 | Total insured-person premium |
| 18 | DSK_TKOSO | N | 12 | Total employer premium |
| 19 | DSK_BIC | N | 12 | Total unemployment premium |
| 20 | DSK_RATE | N | 5 | Premium rate |
| 21 | DSK_PRATE | N | 2 | Commission (پورسانتاژ) rate |
| 22 | DSK_BIMH | N | 12 | Hard and hazardous jobs rate |
| 23 | MON_PYM | C | 3 | Contract row (ردیف پیمان) |

## DSKWOR00 (insured persons, 27 fields)

| # | Field | Type | Max length | Meaning |
|---|---|---|---|---|
| 1 | DSW_ID | C | 10 | Workshop code |
| 2 | DSW_YY | N | 2 | Year |
| 3 | DSW_MM | N | 2 | Month |
| 4 | DSW_LISTNO | C | 12 | List number |
| 5 | DSW_ID1 | C | 10 | Insurance number |
| 6 | DSW_FNAME | C | 100 | First name |
| 7 | DSW_LNAME | C | 100 | Last name |
| 8 | DSW_DNAME | C | 100 | Father's name |
| 9 | DSW_IDNO | C | 15 | Birth certificate number |
| 10 | DSW_IDPLC | C | 100 | Place of issue |
| 11 | DSW_IDATE | C | 8 | Date of issue |
| 12 | DSW_BDATE | C | 8 | Date of birth |
| 13 | DSW_SEX | C | 3 | Gender |
| 14 | DSW_NAT | C | 10 | Nationality |
| 15 | DSW_OCP | C | 100 | Job description |
| 16 | DSW_SDATE | C | 8 | Employment start date |
| 17 | DSW_EDATE | C | 8 | Employment end date |
| 18 | DSW_DD | N | 2 | Days worked |
| 19 | DSW_ROOZ | N | 12 | Daily wage |
| 20 | DSW_MAH | N | 12 | Monthly wage |
| 21 | DSW_MAZ | N | 12 | Monthly benefits |
| 22 | DSW_MASH | N | 12 | Insurable wages and benefits |
| 23 | DSW_TOTL | N | 12 | Total wages and benefits |
| 24 | DSW_BIME | N | 12 | Insured-person premium |
| 25 | DSW_PRATE | N | 2 | Commission rate |
| 26 | DSW_JOB | C | 6 | Job code |
| 27 | PER_NATCOD | C | 10 | National ID |

The version 4 install guide (<https://tamin.ir/file/file/325889>) says a
national ID is not required for foreign nationals.

## What ListDisk 2.7 actually writes

Found by static inspection of `PrjList.exe`, `Conv.dll` and the template DBFs
inside the official 2.7 installer (2012). The program was not run.

- DBF version byte `0x03` (dBASE III, no memo). Language-driver byte: `0x7E`
  in the DSKKAR00 template, `0x00` in the DSKWOR00 template.
- Files are created by filling the installed empty templates.
- Persian text is converted with `win2ira` from `Conv.dll`, i.e. Windows-1256
  to **Iran System**, not Unicode. All 18 call sites are in the export routine,
  covering both the DBF and TXT branches.
- Converted in both: DSK_NAME, DSK_FARM, DSK_ADRS, DSW_FNAME, DSW_LNAME,
  DSW_DNAME, DSW_IDPLC, DSW_OCP. The DBF branch writes DSW_SEX and DSW_NAT from
  constants already in Iran System: `مرد` = `A2 A4 F5`, `زن` = `F6 A5`,
  `ایرانی` = `FC F7 90 A4 FE 90`.
- Text is stored in **visual order**: each run of letters is shaped and reversed,
  while digit runs (`80`-`89`) keep their order.
- Years are written as their last two digits, so 1405 becomes `05`.
- `DSK_KIND` and `DSK_PRATE` are 0; `DSK_RATE` is 23 (employer 20 + unemployment 3).
- `DSK_BIMH` holds the hard-jobs premium amount, not its rate.
- Lists may be numbered `DSKKAR00`, `DSKKAR01`, and so on.
- `win2ira` garbles Persian `ک` (cp1256 `98`), `ؤ` and `ء`. ListYar writes the correct glyphs.
- TXT output appears to be comma-separated, in the same field order.
- All numeric fields have 0 decimals in the templates.

Field widths that differ from the 2013 document:

| Field | Template 2.7 | Document |
|---|---|---|
| DSK_NAME, DSK_FARM, DSK_DISC | 30 | 100 |
| DSK_ADRS | 40 | 100 |
| DSW_ID1 | 8 | 10 |
| DSW_FNAME, DSW_LNAME, DSW_DNAME | 60 | 100 |
| DSW_IDPLC | 30 | 100 |
| DSW_OCP | 50 | 100 |

Field names, order and types are the same in both.

## Open questions

1. Which variant (2.7 widths + Iran System, or 2013 widths + "Unicode") the
   current Tamin upload system accepts. UTF-8 cannot be what is meant, because
   `DSW_SEX` is only 3 bytes wide.
2. Whether the 1400 edition (version 4) changed any of this.

A DBF pair that Tamin accepted recently would answer both. Never attach one to
a public issue: it contains personal data.
