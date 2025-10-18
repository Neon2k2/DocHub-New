#!/usr/bin/env python3
"""
Script to run the DocHub MCP Server
"""

import sys
import os
from pathlib import Path

# Add src to Python path
src_path = Path(__file__).parent / "src"
sys.path.insert(0, str(src_path))

if __name__ == "__main__":
    # Check if we should run HTTP server or stdio server
    if len(sys.argv) > 1 and sys.argv[1] == "--http":
        # Run HTTP server
        from server_http import app
        import uvicorn
        from utils.config import Config
        
        config = Config()
        uvicorn.run(
            app,
            host="0.0.0.0",
            port=config.MCP_SERVER_PORT,
            log_level="info"
        )
    else:
        # Run stdio server
        from server import main
        import asyncio
        asyncio.run(main())

