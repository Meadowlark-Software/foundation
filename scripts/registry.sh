# Answers whether nuget.org or npmjs.com lists a package's version. Sourced by the release scripts.
# Each function returns 0 when the registry lists the version and 1 when it does not, and exits the script on any other
# answer, so a registry that is down never reads as a version that is, or is not, released.

# Takes a registry's 200 or 404 for a URL; nothing else is an answer.
registry_lists() {
  local url="$1" status
  status="$(curl --silent --show-error --output /dev/null --write-out '%{http_code}' "$url")"
  case "$status" in
    200) return 0 ;;
    404) return 1 ;;
    *)
      echo "$url answered $status; expected 200 or 404." >&2
      exit 1
      ;;
  esac
}

# Usage: nuget_has <id> <version>
# nuget.org's flat container keys IDs and versions in lower case.
nuget_has() {
  local id version
  id="$(tr '[:upper:]' '[:lower:]' <<< "$1")"
  version="$(tr '[:upper:]' '[:lower:]' <<< "$2")"
  registry_lists "https://api.nuget.org/v3-flatcontainer/$id/$version/$id.nuspec"
}

# Usage: npm_has <name> <version>
npm_has() {
  registry_lists "https://registry.npmjs.org/$1/$2"
}
