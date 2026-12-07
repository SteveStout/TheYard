#!/usr/bin/env bash
# check_placeholders.sh
#
# Does:      Fails when a tracked file under api/, server/, functions/, src/ or scripts/ carries one of the cop's three
#            placeholders (the version, the date, the record number) whole, printing each file and line and the way to
#            write it instead. The cop's fill turns every whole placeholder in the tree into a number or a date, so a
#            code comment that names the version it was written for passes every local check unfilled and goes red
#            once filled (the history rule in ProductionCommentTests and the ratchet's comments carrying a date or a
#            name). The files that handle the placeholders spell each in two parts (an at sign, the word, an at sign)
#            so the scan finds nothing to exempt; docs/, the changelog and the commit message carry them whole and are
#            not read.
#            One placement is not a hit: a new record's number in the two places every new record names it, its line in
#            DocumentationCatalog.cs and its entry in src/library/decisionRecords/records<n>to<m>.ts. The fill writes the
#            record's number there and nothing reads it as a version or a date.
# Does not:  Read an untracked file, fill or change anything, or judge a comment: one placeholder, anywhere else under
#            those five folders, is a hit.
# Used by:   scripts/preflight.sh (the placeholders check), before every push.
#
#   bash scripts/check_placeholders.sh     exit 0 when clean, 1 with one line per hit (file:line: text)
set -uo pipefail
cd "$(git rev-parse --show-toplevel)" || exit 1

marks=("@""VER@" "@""DATE@" "@""ADR@")
args=()
for mark in "${marks[@]}"; do
  args+=(-e "$mark")
done

# A new record's number where the record is named: the catalogue's line and the menu's entry, the record mark alone.
record='^(api/TheYard\.Api/Shared/Documentation/DocumentationCatalog\.cs|src/library/decisionRecords/records[0-9]+to[0-9]+\.ts):[0-9]+:'
hits=$(git grep -nI -F "${args[@]}" -- api server functions src scripts |
  awk -v record="$record" -v ver="${marks[0]}" -v day="${marks[1]}" -v adr="${marks[2]}" \
    '!($0 ~ record && index($0, adr) && !index($0, ver) && !index($0, day))')
if [ -z "$hits" ]; then
  exit 0
fi
printf '%s\n' "$hits" | cut -c1-200
echo "a placeholder in code is filled by the cop into a version or a date and turns the history rule red:"
echo "name the addendum by its title; a code comment never carries a version"
exit 1
