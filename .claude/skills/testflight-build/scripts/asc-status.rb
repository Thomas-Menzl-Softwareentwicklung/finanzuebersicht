# Read-only: newest builds and all App Store versions.
# BUILD <platform> <marketing> <build> <processing> <testflight state>
# VERSION <platform> <marketing> <state>
require "spaceship"
Spaceship::ConnectAPI.token = Spaceship::ConnectAPI::Token.from(filepath: File.expand_path("~/.appstoreconnect/api_key.json"))
app = Spaceship::ConnectAPI::App.find("de.thomasmenzl.finanzuebersicht") or abort("app not found")
app.get_builds(includes: "preReleaseVersion,buildBetaDetail", sort: "-uploadedDate", limit: 10).first(10).each do |b|
  puts ["BUILD", b.pre_release_version&.platform, b.pre_release_version&.version, b.version, b.processing_state, b.build_beta_detail&.internal_build_state].join(" ")
end
app.get_app_store_versions(limit: 200).each { |v| puts ["VERSION", v.platform, v.version_string, v.app_store_state].join(" ") }
