using FirebirdSql.Data.FirebirdClient;
using FirebirdSql.Data.Isql;
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace DbMetaTool
{
    public static class Program
    {
        // Przykładowe wywołania:
        // build-db --db-dir C:\\db\DBNOWE2.fdb --scripts-dir C:\\scripts\skrypt.sql
        // export-scripts --connection-string "User=SYSDBA;Password=masterkey;Database=C:\DB\DBNOWE2.FDB;DataSource=localhost;Port=3050;Dialect=3;" --output-dir C:\\scripts\"
        // update-db --connection-string "User=SYSDBA;Password=masterkey;Database=C:\DB\DBNOWE4.FDB;DataSource=localhost;Port=3050;Dialect=3;" --scripts-dir "C:\scripts\"
        public static int Main(string[] args)
        {
           //if (args.Length == 0)
           //{
           //    Console.WriteLine("Użycie:");
           //    Console.WriteLine("  build-db --db-dir <ścieżka> --scripts-dir <ścieżka>");
           //    Console.WriteLine("  export-scripts --connection-string <connStr> --output-dir <ścieżka>");
           //    Console.WriteLine("  update-db --connection-string <connStr> --scripts-dir <ścieżka>");
           //    return 1;
           //}

           if (args.Length == 0)
           {
               Console.WriteLine("Nie podano argumentów startowych.");
               Console.WriteLine("Użycie:");
               Console.WriteLine("  build-db --db-dir <ścieżka> --scripts-dir <ścieżka>");
               Console.WriteLine("  export-scripts --connection-string <connStr> --output-dir <ścieżka>");
               Console.WriteLine("  update-db --connection-string <connStr> --scripts-dir <ścieżka>");
               
           
               Console.WriteLine("\nWpisz polecenie ręcznie (lub naciśnij Enter, aby wyjść):");
               string input = Console.ReadLine();
           
               if (string.IsNullOrWhiteSpace(input))
               {
                   return 1; 
               }
           
               args = input.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
           }
            try
            {
                var command = args[0].ToLowerInvariant();

                switch (command)
                {
                    case "build-db":
                        {
                            string dbDir = GetArgValue(args, "--db-dir");
                            string scriptsDir = GetArgValue(args, "--scripts-dir");

                            BuildDatabase(dbDir, scriptsDir);
                            Console.WriteLine("Baza danych została zbudowana pomyślnie.");
                            return 0;
                        }

                    case "export-scripts":
                        {
                            string connStr = GetArgValue(args, "--connection-string");
                            string outputDir = GetArgValue(args, "--output-dir");

                            ExportScripts(connStr, outputDir);
                            Console.WriteLine("Skrypty zostały wyeksportowane pomyślnie.");
                            return 0;
                        }

                    case "update-db":
                        {
                            string connStr = GetArgValue(args, "--connection-string");
                            string scriptsDir = GetArgValue(args, "--scripts-dir");

                            UpdateDatabase(connStr, scriptsDir);
                            Console.WriteLine("Baza danych została zaktualizowana pomyślnie.");
                            return 0;
                        }

                    default:
                        Console.WriteLine($"Nieznane polecenie: {command}");
                        return 1;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Błąd: " + ex.Message);
                return -1;
            }
        }

        public static string GetArgValue(string[] args, string name)
        {
            int idx = Array.IndexOf(args, name);
            if (idx == -1 || idx + 1 >= args.Length)
                throw new ArgumentException($"Brak wymaganego parametru {name}");
            return args[idx + 1];
        }

        /// <summary>
        /// Buduje nową bazę danych Firebird 5.0 na podstawie skryptów.
        /// </summary>
        /// 
        public static void BuildDatabase(string databaseDirectory, string scriptsDirectory)
        {
            try
            {
                string dbPath;
                databaseDirectory = databaseDirectory.Trim().Trim('"');
                scriptsDirectory = scriptsDirectory.Trim().Trim('"'); 
               
                if (databaseDirectory.EndsWith(".fdb", StringComparison.OrdinalIgnoreCase))
                {
                    dbPath = databaseDirectory;
                }
                else
                {
                    if (!Directory.Exists(databaseDirectory))
                    {
                        Directory.CreateDirectory(databaseDirectory);
                    }
                    dbPath = Path.Combine(databaseDirectory, "NewDb.fdb");
                }
                if (File.Exists(dbPath))
                {
                    string folder = Path.GetDirectoryName(dbPath);
                    string fileNameOnly = Path.GetFileNameWithoutExtension(dbPath);
                    string extension = Path.GetExtension(dbPath);
                   
                    string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    string newFileName = $"{fileNameOnly}_{timestamp}{extension}";

                    dbPath = Path.Combine(folder, newFileName);

                    Console.WriteLine($"[Info] Plik bazy już istnieje. Zmieniono nazwę nowej bazy na: {newFileName}");
                }

                var csb = new FbConnectionStringBuilder
                {
                    Database = dbPath,
                    DataSource = "localhost",
                    Port = 3050,
                    UserID = "SYSDBA",
                    Password = "masterkey",
                    Charset = "UTF8",
                    ServerType = FbServerType.Default
                };

                FbConnection.CreateDatabase(csb.ToString(), 16384);
                

                using (FbConnection conn = new FbConnection(csb.ToString()))
                {
                   conn.Open();
              
                   string scriptContent = File.ReadAllText(scriptsDirectory);
                   scriptContent = Regex.Replace(scriptContent, @"SET\s+CLIENTLIB.*?;", "", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                   scriptContent = Regex.Replace(scriptContent, @"SET\s+NAMES.*?;", "", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                   scriptContent = Regex.Replace(scriptContent, @"CREATE\s+DATABASE.*?;", "", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                   scriptContent = Regex.Replace(scriptContent, @"CONNECT\s+.*?;", "", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                   scriptContent = Regex.Replace(scriptContent, @"COMMIT\s+WORK;?", "", RegexOptions.IgnoreCase);

                   var fbScript = new FbScript(scriptContent);
                   fbScript.Parse();

                   var batch = new FbBatchExecution(conn);
                   
                   batch.AppendSqlStatements(fbScript);
                   
                   batch.Execute();
                }
            }
            catch (FirebirdSql.Data.FirebirdClient.FbException fbEx)
            {                
                Console.WriteLine($"Błąd SQL: {fbEx.Message}");

                foreach (var error in fbEx.Errors)
                {
                    Console.WriteLine($"Szczegóły: {error.Message}");
                }
                return;
            }
            catch (Exception ex)
            {
                Console.WriteLine("Błąd tworzenia bazy: " + ex.Message);
                return;
            }        
        }

        /// <summary>
        /// Generuje skrypty metadanych z istniejącej bazy danych Firebird 5.0.
        /// </summary>
        public static void ExportScripts(string connectionString, string outputDirectory)
        {
            outputDirectory = outputDirectory.Trim().Trim('"');
            if (!Directory.Exists(outputDirectory))
            {
                Directory.CreateDirectory(outputDirectory);
            }

            var isqlPath = @"C:\Program Files (x86)\Firebird\Firebird_5_0\isql.exe";
            if (!File.Exists(isqlPath))
            {
                isqlPath = @"C:\Program Files\Firebird\Firebird_5_0\isql.exe";

                if (!File.Exists(isqlPath))
                {
                    Console.WriteLine("Nie znaleziono pliku isql.exe! Upewnij się, że Firebird5.0 jest zainstalowany.");
                    return;
                }
            }

            connectionString = connectionString.Trim().Trim('"');
            var csb = new FirebirdSql.Data.FirebirdClient.FbConnectionStringBuilder(connectionString);
            var dbPath = csb.Database; 
            var user = csb.UserID;
            var pass = csb.Password;
            
            var outputFile = Path.Combine(outputDirectory, "DatabaseScript.sql");

            var arguments = $"-x -u {user} -p {pass} -o \"{outputFile}\" \"localhost:{dbPath}\"";

            var processInfo = new ProcessStartInfo
            {
                FileName = isqlPath,
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using (var process = Process.Start(processInfo))
            {
                if (process == null) return;
                 process.WaitForExit();

                if (process.ExitCode != 0)
                {
                    string error = process.StandardError.ReadToEnd();
                    string output = process.StandardOutput.ReadToEnd();
                    Console.WriteLine($"Error isql: {error}  Output isql :{output}");
                    return;
                }               
            }
        }

        /// <summary>
        /// Aktualizuje istniejącą bazę danych Firebird 5.0 na podstawie skryptów.
        /// </summary>
        public static void UpdateDatabase(string connectionString, string scriptsDirectory)
        {
            connectionString = connectionString.Trim().Trim('"');
            scriptsDirectory = scriptsDirectory.Trim().Trim('"');
            if (!Directory.Exists(scriptsDirectory))
            {
                Console.WriteLine($"Błąd: Katalog ze skryptami nie istnieje: {scriptsDirectory}");
                return;
            }

            var scriptFiles = Directory.GetFiles(scriptsDirectory, "*.sql")
                                       .OrderBy(f => f)
                                       .ToList();

            if (scriptFiles.Count == 0)
            {
                Console.WriteLine("Brak plików .sql w podanym katalogu.");
                return;
            }
            Console.WriteLine($"Znaleziono {scriptFiles.Count} skryptów do wykonania.");
            
            using (FbConnection conn = new FbConnection(connectionString))
            {
                try
                {
                    conn.Open();

                    foreach (var filePath in scriptFiles)
                    {
                        string fileName = Path.GetFileName(filePath);
                        Console.WriteLine($"--- Wykonywanie: {fileName} ---");

                        try
                        {
                            ExecuteScriptFile(conn, filePath);
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"[BŁĄD] Wystąpił błąd w pliku {fileName}!");
                            Console.WriteLine($"Treść błędu: {ex.Message}");
                            throw;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"KRYTYCZNY BŁĄD AKTUALIZACJI: {ex.Message}");
                    return;
                }
            }
        }
        private static void ExecuteScriptFile(FbConnection conn, string filePath)
        {
            string scriptContent = File.ReadAllText(filePath);
            scriptContent = Regex.Replace(scriptContent, @"/\*.*?\*/", "", RegexOptions.Singleline);
            scriptContent = Regex.Replace(scriptContent, @"SET\s+CLIENTLIB.*?;", "", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            scriptContent = Regex.Replace(scriptContent, @"SET\s+NAMES.*?;", "", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            scriptContent = Regex.Replace(scriptContent, @"SET\s+SQL\s+DIALECT.*?;", "", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            scriptContent = Regex.Replace(scriptContent, @"CREATE\s+DATABASE.*?;", "", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            scriptContent = Regex.Replace(scriptContent, @"CONNECT\s+.*?;", "", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            scriptContent = Regex.Replace(scriptContent, @"COMMIT\s+WORK;?", "", RegexOptions.IgnoreCase);
            scriptContent = Regex.Replace(scriptContent, @"SET\s+AUTODDL.*?;", "", RegexOptions.IgnoreCase | RegexOptions.Singleline);

            var fbScript = new FbScript(scriptContent);
            fbScript.Parse();

            if (fbScript.Results.Count == 0)
            {
                Console.WriteLine("   (Pominięto - brak komend w pliku)");
                return;
            }

            FbTransaction transaction = conn.BeginTransaction();
            
            try
            {
                foreach (var statementObj in fbScript.Results)
                {
                    string sqlCommand = statementObj.Text;
                    if (sqlCommand.Trim().StartsWith("SET TERM", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }                   
                    if (sqlCommand.Equals("COMMIT WORK;", StringComparison.OrdinalIgnoreCase) ||
                        sqlCommand.Equals("COMMIT;", StringComparison.OrdinalIgnoreCase) )
                    {
                        transaction.Commit();
                        transaction.Dispose();
                        transaction = conn.BeginTransaction(); 
                        continue;
                    }
                    if (sqlCommand.Trim().StartsWith("INSERT", StringComparison.OrdinalIgnoreCase))
                    {
                        transaction.Commit();
                        transaction.Dispose();
                        transaction = conn.BeginTransaction();
                    }
                    if (!sqlCommand.TrimEnd().EndsWith(";") && !sqlCommand.Contains("END^") && !sqlCommand.Contains("END ^"))
                    {
                        sqlCommand += ";";
                    }
                    if (string.IsNullOrWhiteSpace(sqlCommand)) continue;

                    using (FbCommand cmd = new FbCommand(sqlCommand, conn, transaction))
                    {
                        try
                        {
                            cmd.ExecuteNonQuery();
                        }
                        catch (FbException ex)
                        {
                            if (ex.Message.Contains("violation of PRIMARY or UNIQUE KEY") ||
                                ex.Message.Contains("already exists") ||
                                ex.ErrorCode == 335544665 ||
                                ex.ErrorCode == 335544351)
                            {
                                string objectName = "obiekt";
                                var parts = sqlCommand.Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                                if (parts.Length >= 3) objectName = parts[2];

                                var oldColor = Console.ForegroundColor;
                                Console.ForegroundColor = ConsoleColor.DarkYellow;
                                Console.WriteLine($"   [Info] Obiekt już istnieje (pominięto): {sqlCommand.Split(' ')[2]}");
                                Console.ForegroundColor = oldColor;
                            }
                            else
                            {
                                Console.ForegroundColor = ConsoleColor.Red;
                                Console.WriteLine($"\n[BŁĄD SQL] Na komendzie:\n{sqlCommand}\n");
                                Console.ForegroundColor = ConsoleColor.Gray;
                                throw;
                            }
                        }
                    }
                }
                transaction.Commit();
            }
            catch (Exception e)
            {
                transaction.Rollback();
                throw e; 
            }
            finally
            {
                if (transaction != null)
                {
                    transaction.Dispose();
                }
            }

        }
    }
    
}
