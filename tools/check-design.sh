#!/usr/bin/env bash
# The design-system gate (docs/design-system.md section 8):
#   1. measured colours: contrast gates pass and Tokens.Generated.fs is current;
#   2. no raw type, space, radius or colour literals in UI sources outside the token files.
# Existing violations are listed in tools/design-baseline.txt; the baseline may only shrink.
#   tools/check-design.sh                  verify
#   tools/check-design.sh --update-baseline  rewrite the baseline from the current violations
set -euo pipefail

repo="$(cd "$(dirname "$0")/.." && pwd)"
cd "${repo}"

python3 tools/gen-tokens.py --check

baseline="tools/design-baseline.txt"
found="$(mktemp)"
trap 'rm -f "${found}"' EXIT

# Token homes are the only places allowed to define raw values.
xaml_files=$(git ls-files 'src/Pulse.App/*.xaml' 'src/Pulse.UI/*.xaml' | sort)
fs_files=$(git ls-files 'src/Pulse.App/*.fs' 'src/Pulse.UI/*.fs' | grep -v -e '/SelfCheck.fs$' | sort)

xaml_pattern='(FontSize|FontFamily|FontWeight|CornerRadius)="|(Margin|Padding)="-?[0-9]|="#[0-9A-Fa-f]{3,8}"|Property="(FontSize|FontFamily|FontWeight|Margin|Padding|CornerRadius)" Value="[^{]'
fs_pattern='Color\.From(Rgb|Argb)|FontFamily\("|FontWeights?[.( ]|Thickness\( *-?[0-9]|CornerRadius\( *-?[0-9]|FontSize *= *[0-9]|"#[0-9A-Fa-f]{3,8}"'

for file in ${xaml_files}; do
  if grep -qE "${xaml_pattern}" "${file}"; then echo "${file}" >> "${found}"; fi
done
for file in ${fs_files}; do
  if grep -qE "${fs_pattern}" "${file}"; then echo "${file}" >> "${found}"; fi
done
sort -u -o "${found}" "${found}"

if [[ "${1:-}" == "--update-baseline" ]]; then
  cp "${found}" "${baseline}"
  echo "baseline updated: $(wc -l < "${baseline}" | tr -d ' ') files"
  exit 0
fi

touch "${baseline}"
status=0
new="$(comm -13 <(sort -u "${baseline}") "${found}")"
fixed="$(comm -23 <(sort -u "${baseline}") "${found}")"

if [[ -n "${new}" ]]; then
  echo "FAIL raw type/space/radius/colour literals in files that were clean (use tokens):"
  echo "${new}" | sed 's/^/  /'
  status=1
fi
if [[ -n "${fixed}" ]]; then
  echo "FAIL files are clean now; remove them from ${baseline} (tools/check-design.sh --update-baseline):"
  echo "${fixed}" | sed 's/^/  /'
  status=1
fi

if [[ ${status} -eq 0 ]]; then
  echo "design literal gate: PASS ($(wc -l < "${baseline}" | tr -d ' ') baseline files still to migrate)"
fi
exit ${status}
