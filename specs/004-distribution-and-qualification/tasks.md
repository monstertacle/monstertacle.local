# Tasks for distribution and qualification

- [x] T001 Specify native Linux x64 and Windows x64 self-contained archives.
- [x] T002 Implement locked restore, qualification, packaging and SHA-256 integrity files.
- [x] T003 Publish both native CI archives with checksums. Download and verify both hashes, run the extracted Linux executable and confirm the Windows executable is present.

The native checks exercise the executable before upload. [Native acceptance and package artifacts](https://github.com/monstertacle/monstertacle.local/actions/runs/47520453829).
