# RPM für Fedora (self-contained .NET-Anwendung, keine .NET-Installation nötig).
# Gebaut in der Pipeline: rpmbuild -bb --define "pkgversion X.Y.Z" --define "srcdir <Repo>" --define "pubdir <Ordner mit MarkDownViewer/>"
%global debug_package %{nil}
%global __os_install_post %{nil}
%global __strip /bin/true
AutoReqProv: no

Name:           markdown-viewer
Version:        %{pkgversion}
Release:        1%{?dist}
Summary:        Markdown-Viewer für verlinkte Dokumentationen
License:        LicenseRef-Proprietary
URL:            https://github.com/mikefogel/MarkDown
ExclusiveArch:  x86_64
Requires:       webkit2gtk4.1
Requires:       gtk3

%description
Zeigt Markdown-Dokumentationen aus mehreren verlinkten Dateien an, mit Mermaid,
Formeln, Suche im ganzen Baum und Druck des kompletten Dokumentenbaums.

%prep

%build

%install
install -d %{buildroot}/opt/markdown-viewer
cp -a %{pubdir}/MarkDownViewer/. %{buildroot}/opt/markdown-viewer/
chmod 755 %{buildroot}/opt/markdown-viewer/MarkDownViewer
install -d %{buildroot}%{_bindir}
ln -s /opt/markdown-viewer/MarkDownViewer %{buildroot}%{_bindir}/markdown-viewer
install -Dm644 %{srcdir}/packaging/markdown-viewer.desktop %{buildroot}%{_datadir}/applications/markdown-viewer.desktop
install -Dm644 %{srcdir}/src/MarkDownViewer/Assets/icon.png %{buildroot}%{_datadir}/icons/hicolor/256x256/apps/markdown-viewer.png

%files
/opt/markdown-viewer
%{_bindir}/markdown-viewer
%{_datadir}/applications/markdown-viewer.desktop
%{_datadir}/icons/hicolor/256x256/apps/markdown-viewer.png

%changelog
* Fri Dec 04 2026 Michael Fogel <michael_fogel@web.de> - %{pkgversion}-1
- Automatisch aus der Pipeline gebaut
