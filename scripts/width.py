import re


def line_width(path, product="Xin"):
    # Python normalizes CR and CRLF. Only these other separators end a C# line.
    text = path.read_text(encoding="utf-8-sig")
    for number, line in enumerate(re.split(r"[\n\x85\u2028\u2029]", text), 1):
        if len(line.expandtabs(4)) > 100:
            yield f"{path}:{number}:1: error {product.upper()}001: Keep lines within 100 columns."
