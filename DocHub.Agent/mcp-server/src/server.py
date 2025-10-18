#!/usr/bin/env python3
"""
DocHub MCP Server - Main entry point for the MCP-based AI agent
"""

import asyncio
import logging
import os
from pathlib import Path
from typing import Any, Dict, List, Optional

from mcp.server import Server
from mcp.server.models import InitializationOptions
from mcp.server.stdio import stdio_server
from mcp.types import (
    CallToolRequest,
    CallToolResult,
    ListToolsRequest,
    ListToolsResult,
    Tool,
    TextContent,
    ImageContent,
    EmbeddedResource,
)

from auth.jwt_handler import JWTHandler
from clients.dochub_client import DocHubClient
from tools.email_tools import EmailTools
from tools.document_tools import DocumentTools
from tools.excel_tools import ExcelTools
from tools.file_tools import FileTools
from tools.dashboard_tools import DashboardTools
from utils.config import Config
from utils.logger import setup_logger

# Initialize logger
logger = setup_logger(__name__)

# Initialize MCP server
server = Server("dochub-agent")

# Initialize components
config = Config()
jwt_handler = JWTHandler(config)
dochub_client = DocHubClient(config, jwt_handler)

# Initialize tool modules
email_tools = EmailTools(dochub_client, config)
document_tools = DocumentTools(dochub_client, config)
excel_tools = ExcelTools(dochub_client, config)
file_tools = FileTools(dochub_client, config)
dashboard_tools = DashboardTools(dochub_client, config)

# Combine all tools
all_tools = {
    **email_tools.get_tools(),
    **document_tools.get_tools(),
    **excel_tools.get_tools(),
    **file_tools.get_tools(),
    **dashboard_tools.get_tools(),
}

@server.list_tools()
async def handle_list_tools() -> List[Tool]:
    """List all available tools"""
    logger.info(f"Listing {len(all_tools)} available tools")
    return list(all_tools.values())

@server.call_tool()
async def handle_call_tool(name: str, arguments: Dict[str, Any]) -> List[TextContent | ImageContent | EmbeddedResource]:
    """Handle tool calls"""
    logger.info(f"Calling tool: {name} with arguments: {arguments}")
    
    try:
        if name not in all_tools:
            raise ValueError(f"Unknown tool: {name}")
        
        # Get the tool handler based on tool name
        if name.startswith('send_experience_letters'):
            result = await email_tools.send_experience_letters(arguments)
        elif name.startswith('send_bulk_emails'):
            result = await email_tools.send_bulk_emails(arguments)
        elif name.startswith('get_email_status'):
            result = await email_tools.get_email_status(arguments)
        elif name.startswith('get_email_history'):
            result = await email_tools.get_email_history(arguments)
        elif name.startswith('generate_documents'):
            result = await document_tools.generate_documents(arguments)
        elif name.startswith('list_templates'):
            result = await document_tools.list_templates(arguments)
        elif name.startswith('upload_template'):
            result = await document_tools.upload_template(arguments)
        elif name.startswith('get_letter_types'):
            result = await document_tools.get_letter_types(arguments)
        elif name.startswith('read_excel_from_system'):
            result = await excel_tools.read_excel_from_system(arguments)
        elif name.startswith('process_excel_data'):
            result = await excel_tools.process_excel_data(arguments)
        elif name.startswith('get_employee_list'):
            result = await excel_tools.get_employee_list(arguments)
        elif name.startswith('analyze_excel_structure'):
            result = await excel_tools.analyze_excel_structure(arguments)
        elif name.startswith('read_file_from_system'):
            result = await file_tools.read_file_from_system(arguments)
        elif name.startswith('upload_file_to_dochub'):
            result = await file_tools.upload_file_to_dochub(arguments)
        elif name.startswith('list_user_files'):
            result = await file_tools.list_user_files(arguments)
        elif name.startswith('download_file_from_dochub'):
            result = await file_tools.download_file_from_dochub(arguments)
        elif name.startswith('get_file_info'):
            result = await file_tools.get_file_info(arguments)
        elif name.startswith('get_dashboard_data'):
            result = await dashboard_tools.get_dashboard_data(arguments)
        elif name.startswith('get_analytics'):
            result = await dashboard_tools.get_analytics(arguments)
        elif name.startswith('get_signatures'):
            result = await dashboard_tools.get_signatures(arguments)
        elif name.startswith('upload_signature'):
            result = await dashboard_tools.upload_signature(arguments)
        else:
            raise ValueError(f"Unknown tool: {name}")
        
        # Return the result as text content
        return [TextContent(type="text", text=str(result))]
        
    except Exception as e:
        logger.error(f"Error executing tool {name}: {str(e)}")
        return [TextContent(type="text", text=f"Error: {str(e)}")]

async def main():
    """Main entry point"""
    logger.info("Starting DocHub MCP Server...")
    
    # Ensure temp directory exists
    temp_path = Path(config.TEMP_FILE_PATH)
    temp_path.mkdir(exist_ok=True)
    
    logger.info(f"Temp directory: {temp_path.absolute()}")
    logger.info(f"DocHub API URL: {config.DOCHUB_API_URL}")
    logger.info(f"Available tools: {list(all_tools.keys())}")
    
    # Run the server
    async with stdio_server() as (read_stream, write_stream):
        await server.run(
            read_stream,
            write_stream,
            InitializationOptions(
                server_name="dochub-agent",
                server_version="1.0.0",
                capabilities=server.get_capabilities(
                    notification_options=None,
                    experimental_capabilities=None,
                ),
            ),
        )

if __name__ == "__main__":
    asyncio.run(main())
