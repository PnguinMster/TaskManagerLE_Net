// Project-wide usings: each line here applies to every .cs file in this project.
// Razor views use Views/_ViewImports.cshtml instead, which repeats the alias below.

// ImplicitUsings brings in System.Threading.Tasks, which has its own TaskStatus enum.
// This alias makes "TaskStatus" always mean ours.
global using TaskStatus = TaskManagerLE.Models.Enums.TaskStatus;
