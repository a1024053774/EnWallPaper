import SwiftUI
import WallCore

struct ExtensionsView: View {
    @EnvironmentObject var model: AppModel
    @Binding var tab: Tab
    @StateObject private var loading = Box(false)
    @StateObject private var choice = Box<String?>(nil)
    @StateObject private var failed = Box(false)

    @StateObject private var folderError = Box(false)
    @StateObject private var copied = Box<String?>(nil)
    @StateObject private var prompt = Box("snowPrompt")
    private let skill = URL(string: "https://github.com/a1024053774/EnWallPaper/blob/main/skills/enwallpaper-section/SKILL.md")!

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 18) {
                Text(L.t("extensions")).font(Theme.serif(26, weight: .bold))
                DoubleRule()
                Text(L.t("packClass")).font(Theme.serif(20, weight: .bold))
                HStack(alignment: .top, spacing: 30) {
                    VStack(alignment: .leading, spacing: 16) {
                        Text(L.t("albumEdition")).font(Theme.serif(16, italic: true))
                        Text(L.t("swiftGallery")).font(Theme.masthead(52))
                        Text(L.t("packIntro")).font(Theme.serif(17)).lineSpacing(6)
                    }
                    Spacer()
                    VStack(alignment: .leading, spacing: 15) {
                        if let first = SwiftAlbum.all.first {
                            let preferred = choice.value ?? model.album?.id ?? "1989tv"
                            let selected = SwiftAlbum.all.first { $0.id == preferred } ?? first
                            Picker(L.t("album"), selection: Binding(get: { selected.id }, set: { choice.value = $0 })) {
                                ForEach(SwiftAlbum.all) { entry in
                                    Text(entry.title).tag(entry.id)
                                }
                            }
                            Button(L.t("packBrowse")) {
                                model.selectAlbum(.album(selected))
                                tab = .browse
                            }.buttonStyle(InkButtonStyle())
                        } else {
                            Button(L.t("packInstall")) {
                                loading.value = true
                                failed.value = false
                                Task {
                                    do { try await AlbumPack.download() }
                                    catch { failed.value = true }
                                    loading.value = false
                                }
                            }.buttonStyle(InkButtonStyle()).disabled(loading.value)
                            if loading.value { ProgressView() }
                            if failed.value { Text(L.t("packError")) }
                        }
                        Text(L.t("packNotice")).font(Theme.serif(14)).foregroundStyle(Theme.muted).lineSpacing(4)
                        Link(L.t("packSources"), destination: URL(string: "https://a1024053774.github.io/EnWallPaper/extensions.html")!)
                    }.frame(width: 340)
                }.padding(.vertical, 14)
                DoubleRule()
                Text(L.t("toolClass")).font(Theme.serif(20, weight: .bold))
                HStack(alignment: .top, spacing: 30) {
                    VStack(alignment: .leading, spacing: 14) {
                        Text(L.t("studio")).font(Theme.serif(34, weight: .bold))
                        Text(L.t("studioIntro")).font(Theme.serif(17)).lineSpacing(5)
                        ForEach(LocalSection.catalog.sections) { section in
                            Button(section.title + "  ·  " + String(section.works.count)) {
                                model.selectAlbum(.section(section))
                                tab = .browse
                            }.buttonStyle(QuietButtonStyle(active: true))
                        }
                    }
                    Spacer()
                    VStack(alignment: .leading, spacing: 12) {
                        Text(L.t("studioGuide")).font(Theme.serif(14)).lineSpacing(4)
                        Button(L.t("openStudio")) {
                            do {
                                try FileManager.default.createDirectory(at: LocalSection.directory, withIntermediateDirectories: true)
                                folderError.value = !NSWorkspace.shared.open(LocalSection.directory)
                            } catch { folderError.value = true }
                        }.buttonStyle(QuietButtonStyle(active: true))
                        Link(L.t("studioDocs"), destination: skill)
                        if folderError.value || !LocalSection.catalog.rejected.isEmpty {
                            Text(L.t("studioError")).foregroundStyle(Theme.muted)
                            ForEach(LocalSection.catalog.rejected, id: \.self) { name in
                                Text(L.t("studioSkipped") + " · " + name)
                            }
                        }
                    }.frame(width: 340)
                }
                DisclosureGroup(L.t("promptTitle")) {
                    VStack(alignment: .leading, spacing: 12) {
                        Picker(L.t("promptTitle"), selection: $prompt.value) {
                            Text(L.t("snowTitle")).tag("snowPrompt")
                            Text(L.t("coastTitle")).tag("studioPrompt")
                            Text(L.t("editTitle")).tag("editPrompt")
                        }.labelsHidden().pickerStyle(.segmented)
                        Text(L.t(prompt.value)).font(Theme.serif(17)).lineSpacing(5)
                            .fixedSize(horizontal: false, vertical: true).textSelection(.enabled)
                        Button(L.t(copied.value == prompt.value ? "copiedStudio" : "copyStudio")) {
                            let board = NSPasteboard.general
                            board.clearContents()
                            copied.value = board.setString(instructions(prompt.value), forType: .string) ? prompt.value : nil
                        }.buttonStyle(InkButtonStyle())
                    }.padding(.vertical, 12)
                    .onChange(of: prompt.value) { _, _ in copied.value = nil }
                }.font(Theme.serif(18, weight: .bold))
                InkRule(weight: 0.7)
            }.padding(.vertical, 16)
        }
    }

    func instructions(_ key: String) -> String {
        [L.t(key), L.t("promptTail"), skill.absoluteString, LocalSection.directory.path].joined(separator: "\n")
    }
}
