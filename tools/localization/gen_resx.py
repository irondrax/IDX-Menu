# Generates Strings.resx (English) and Strings.de.resx (German) from strings.py.
# Usage (from the repository root):
#   python3 tools/localization/gen_resx.py tools/localization/strings.py src/IdxMenu.Core/Localization
import os, sys, runpy
from xml.sax.saxutils import escape
S = runpy.run_path(sys.argv[1])["S"]
out = sys.argv[2]
os.makedirs(out, exist_ok=True)
HEAD = '''<?xml version="1.0" encoding="utf-8"?>
<!-- Localized UI strings. Strings.resx = English (neutral), Strings.de.resx = German.
     Every key must exist in both files (enforced by LocalizationTests). -->
<root>
  <resheader name="resmimetype"><value>text/microsoft-resx</value></resheader>
  <resheader name="version"><value>2.0</value></resheader>
  <resheader name="reader"><value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>
  <resheader name="writer"><value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>
'''
for idx, name in ((0, "Strings.resx"), (1, "Strings.de.resx")):
    with open(f"{out}/{name}", "w", encoding="utf-8") as f:
        f.write(HEAD)
        for k in sorted(S):
            f.write(f'  <data name="{k}" xml:space="preserve"><value>{escape(S[k][idx])}</value></data>\n')
        f.write("</root>\n")
print(len(S), "keys")
