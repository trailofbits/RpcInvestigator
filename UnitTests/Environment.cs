//
// Copyright (c) 2022-present, Trail of Bits, Inc.
// All rights reserved.
//
// This source code is licensed in accordance with the terms specified in
// the LICENSE file found in the root directory of this source tree.
//
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RpcInvestigator;
using System;
using System.IO;

namespace UnitTests
{
    internal class Environment
    {
        public Settings m_Settings;
        public RpcLibrary m_Library;

        public Environment()
        {
        }

        public void Initialize()
        {
            TraceLogger.Initialize();

            try
            {
                // Discover the installed SDK without reading a developer's saved settings.
                m_Settings = new Settings();
            }
            catch (Exception ex)
            {
                Assert.Fail("Exception loading default settings: " + ex.Message);
            }

            Assert.IsTrue(File.Exists(m_Settings.m_DbghelpPath),
                "Install the x64 Windows SDK or Debugging Tools for Windows to supply dbghelp.dll.");

            try
            {
                //
                // Important: each instance of Environment must setup a database unique
                // to the caller, as the database is not meant to be thread-safe and
                // tests can run in parallel.
                //
                m_Library = new RpcLibrary(Path.GetRandomFileName());
                m_Library.Load();
                //
                // Wipe any existing entries from a prior test.
                //
                m_Library.Clear();
                m_Library.Save();
            }
            catch (Exception ex)
            {
                Assert.Fail("Exception loading default library: " + ex.Message);
            }

            Assert.AreEqual(0, m_Library.GetServerCount());
        }
    }
}
